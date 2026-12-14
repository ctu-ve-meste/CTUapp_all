using CtuApp.Backend.Models;
using CtuApp.Backend.Services;
using CtuApp.Backend.Workers;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using System.Text;
using System.Threading.RateLimiting;

var builder = WebApplication.CreateBuilder(args);

var jwtKeyValue = builder.Configuration["Jwt:Key"];
if (string.IsNullOrEmpty(jwtKeyValue) || jwtKeyValue.Length < 32)
{
    throw new InvalidOperationException("Jwt:Key musí být nastaven a mít alespoň 32 znaků.");
}
// Povolení starých Windows kódování (pro Kosmas XML feed windows-1250)
System.Text.Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance);

// 1. CORS a Forwarded Headers (nutné pro Docker/Proxy)
builder.Services.AddCors(options =>
{
    options.AddPolicy("StrictCors", policy =>
    {
        policy.WithOrigins("https://ctuvemeste.cz", "https://www.ctuvemeste.cz")
              .AllowAnyMethod()
              .AllowAnyHeader();
    });
});

// Hlavičce X-Forwarded-For se věří jen od proxy z privátních sítí (viz TrustedProxies), jinak by si
// kdokoli připojený na port 5000 nastavil libovolnou IP a obešel limity po IP.
builder.Services.Configure<ForwardedHeadersOptions>(options =>
    CtuApp.Backend.Services.TrustedProxies.Configure(options, builder.Configuration));

builder.Services.AddControllers(o => o.Filters.Add<CtuApp.Backend.Filters.UnauthorizedExceptionFilter>());
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new Microsoft.OpenApi.Models.OpenApiInfo { Title = "CtuApp API", Version = "v1" });

    // Změněno z X-Api-Key na JWT Bearer
    c.AddSecurityDefinition("Bearer", new Microsoft.OpenApi.Models.OpenApiSecurityScheme
    {
        Description = "Zadej token ve formátu: Bearer {tvůj_vygenerovaný_JWT_token}",
        Name = "Authorization",
        In = Microsoft.OpenApi.Models.ParameterLocation.Header,
        Type = Microsoft.OpenApi.Models.SecuritySchemeType.ApiKey, // Musí zůstat ApiKey kvůli způsobu, jak to Swagger do hlavičky vkládá
        Scheme = "Bearer"
    });

    c.AddSecurityRequirement(new Microsoft.OpenApi.Models.OpenApiSecurityRequirement
    {
        {
            new Microsoft.OpenApi.Models.OpenApiSecurityScheme
            {
                Reference = new Microsoft.OpenApi.Models.OpenApiReference
                {
                    Type = Microsoft.OpenApi.Models.ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            },
            Array.Empty<string>()
        }
    });
});

// PostgreSQL místo SQLite. 
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(connectionString));

builder.WebHost.UseUrls("http://+:8080");
builder.Services.AddSingleton<NotificationService>();

// --- OPRAVENÝ RATE LIMITING ---
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    // GLOBÁLNÍ OMEZOVAČ: Automaticky chrání všechny endpointy proti DoS útokům z jedné IP adresy
    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
    {
        var clientIp = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        return RateLimitPartition.GetFixedWindowLimiter(clientIp, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 100, // 100 požadavků za minutu z jedné IP je pro běžné mobilní používání dostatečné
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0
        });
    });

    // ZÁLOŽNÍ POLITIKA: Můžeš ručně aplikovat přes [EnableRateLimiting("strict")] nad jakýkoliv controller/endpoint
    options.AddPolicy("strict", context => PerIpFixedWindow(context, "strict", TimeSpan.FromMinutes(1), 10));

    // Přísný limit specificky proti brute-force admin hesla (nezávislý na obecném "strict",
    // který je sdílený s běžnými admin akcemi a je pro krátké heslo příliš benevolentní).
    options.AddPolicy("adminLogin", context => PerIpFixedWindow(context, "adminLogin", TimeSpan.FromMinutes(15), 5));

    // Registrace nového zařízení vytváří DB záznamy - omezit tvrději než obecné endpointy,
    // aby šlo hůř zaplavit databázi libovolnými DeviceId z jedné IP. Limit je vyšší než u admin
    // loginu, protože se za NAT/školní Wi-Fi může skrývat víc legitimních zařízení najednou.
    // Zadávání kódu pro přenos: kód má ~48 bitů a platí 15 minut, přesto držíme brute-force při zemi.
    options.AddPolicy("transferClaim", context => PerIpFixedWindow(context, "transferClaim", TimeSpan.FromMinutes(15), 10));

    options.AddPolicy("deviceRegister", context => PerIpFixedWindow(context, "deviceRegister", TimeSpan.FromMinutes(10), 20));
});

// Pojmenované limity platí pro každou IP zvlášť. Dřív měly jedno počítadlo pro všechny: 20 registrací
// za 10 minut pro celou appku (na festivalu by se noví uživatelé nezaregistrovali) a jeden útočník mohl
// zablokovat admin login všem.
static RateLimitPartition<string> PerIpFixedWindow(HttpContext context, string name, TimeSpan window, int limit) =>
    RateLimitPartition.GetFixedWindowLimiter($"{name}:{context.Connection.RemoteIpAddress}", _ => new FixedWindowRateLimiterOptions
    {
        Window = window,
        PermitLimit = limit,
        QueueLimit = 0
    });
// ------------------------------

builder.Services.AddSingleton<CtuApp.Backend.Services.CoverAvailability>();
builder.Services.AddHostedService<CtuApp.Backend.Services.CoverAvailabilitySeeder>();
builder.Services.AddHostedService<CoverCleanupWorker>();
builder.Services.AddHostedService<DataImportDailyWorker>();
builder.Services.AddHostedService<DatingCacheWarmupWorker>();
builder.Services.AddHostedService<StreakFreezeBackgroundService>();
builder.Services.AddHostedService<TransferCleanupWorker>();
builder.Services.AddHttpClient<EuromediaDownloadService>(client =>
{
    client.BaseAddress = new Uri("https://vo.knizniweb.cz/");
    client.Timeout = TimeSpan.FromMinutes(10); // Extrémně velký timeout pro gigantické ZIPy
});

builder.Services.AddScoped<EuromediaParserService>();
builder.Services.AddHttpClient<KosmasDownloadService>();
builder.Services.AddScoped<KosmasParserService>();
builder.Services.AddScoped<DatingCacheService>();
builder.Services.AddHttpClient<NkpDownloadService>(client =>
{
    client.Timeout = TimeSpan.FromMinutes(3); // aleph.nkp.cz umí na velké MARC21 stránce viset i přes minutu
});
builder.Services.AddScoped<NkpParserService>();

builder.Services.AddHttpClient();

// Vyhrazený klient pro stahování obálek z URL pocházejících z externích zdrojů (DB feedy, Google Books).
// ConnectCallback vynucuje, že se skutečně připojí jen na veřejnou IP ověřenou těsně před samotným
// TCP handshake - viz CtuApp.Backend.Services.SsrfProtection.
builder.Services.AddHttpClient("SafeImageFetch", client =>
{
    client.Timeout = TimeSpan.FromSeconds(5);
    client.DefaultRequestHeaders.Add("Referer", "https://www.ctuvemeste.cz/");
    client.DefaultRequestHeaders.Add("User-Agent", "CtuApp-Bot/1.0 (+https://www.ctuvemeste.cz)");
})
.ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
{
    ConnectCallback = CtuApp.Backend.Services.SsrfProtection.ConnectAsync,
    ConnectTimeout = TimeSpan.FromSeconds(5)
});

builder.Services.AddMemoryCache();
builder.Services.AddSingleton(TimeProvider.System);

builder.Services.AddHttpContextAccessor();
builder.Services.AddSingleton<Microsoft.AspNetCore.Authorization.IAuthorizationHandler, CtuApp.Backend.Authorization.AdminAuthorizationHandler>();
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("AdminOnly", policy =>
        policy.Requirements.Add(new CtuApp.Backend.Authorization.AdminRequirement()));
    options.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build();
});

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = builder.Configuration["Jwt:Issuer"],
            ValidAudience = builder.Configuration["Jwt:Audience"],
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(builder.Configuration["Jwt:Key"]!))
        };
        // Uživatelský token platí jen s aktuální verzí relace v databázi (přenos, výmaz i nová registrace ji mění).
        // Tokeny bez claimu DeviceId (admin login s AdminAccess) mají vlastní režim a touto kontrolou neprocházejí.
        options.Events = new JwtBearerEvents
        {
            OnTokenValidated = async ctx =>
            {
                var principal = ctx.Principal;
                var deviceId = principal?.FindFirst("DeviceId")?.Value;
                if (string.IsNullOrEmpty(deviceId))
                {
                    if (principal?.FindFirst("AdminAccess")?.Value != "true") ctx.Fail("Token bez identity.");
                    return;
                }
                // Zařízení označené jako admin (Admin:DeviceId) nemá přihlašovací záznam; zůstává v původním režimu.
                var adminId = ctx.HttpContext.RequestServices.GetRequiredService<IConfiguration>()["Admin:DeviceId"];
                if (!string.IsNullOrEmpty(adminId) && deviceId == adminId) return;

                var sv = principal!.FindFirst(CtuApp.Backend.Services.IdentitySessions.SessionClaim)?.Value;
                if (string.IsNullOrEmpty(sv)) { ctx.Fail("Token bez verze relace."); return; }

                var db = ctx.HttpContext.RequestServices.GetRequiredService<AppDbContext>();
                var current = await db.DeviceCredentials.AsNoTracking()
                    .Where(d => d.DeviceId == deviceId)
                    .Select(d => d.SessionVersion)
                    .FirstOrDefaultAsync(ctx.HttpContext.RequestAborted);
                if (current is null || !CtuApp.Backend.Services.IdentitySessions.VersionsEqual(current, sv))
                    ctx.Fail("Relace už neplatí.");
            }
        };
    });
builder.WebHost.UseSentry(o =>
{
    o.Dsn = Environment.GetEnvironmentVariable("SENTRY_DSN") ?? "";
    o.Environment = builder.Environment.EnvironmentName.ToLower();
    // Dřív 1.0 (trasoval se každý požadavek) – na slabém VPS zbytečná režie. Lze přepsat proměnnou
    // SENTRY_TRACES_SAMPLE_RATE (0–1), např. dočasně na 1.0 při ladění výkonu.
    o.TracesSampleRate = double.TryParse(Environment.GetEnvironmentVariable("SENTRY_TRACES_SAMPLE_RATE"),
        System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var rate)
        && rate is >= 0 and <= 1 ? rate : 0.2;
});

var app = builder.Build();

app.UseForwardedHeaders();
app.UseCors("StrictCors");
app.UseRateLimiter(); // Middleware nyní fyzicky vynucuje globální limit

// ZMĚNA: Swagger se spustí pouze ve vývojovém prostředí (lokálně)
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

// Statické soubory (admin.html apod.) musí jít před auth middlewarem - jinak je
// globální FallbackPolicy (RequireAuthenticatedUser) zablokuje, protože v době
// UseAuthorization ještě není namatchovaný žádný endpoint pro static file request.
app.UseStaticFiles();

app.UseAuthentication();
app.UseAuthorization();

app.Use(async (context, next) =>
{
    // Zkusíme najít "DeviceId" claim z právě ověřeného JWT tokenu
    var deviceId = context.User.FindFirst("DeviceId")?.Value;

    if (!string.IsNullOrEmpty(deviceId))
    {
        // Spárujeme tento serverový request se stejným DeviceId, jaké má mobil
        SentrySdk.ConfigureScope(scope =>
        {
            // Jen otisk DeviceId (stejně jako mobilní appka), ne samotný identifikátor.
            scope.User = new Sentry.SentryUser { Id = CtuApp.Backend.Services.PrivacyHash.Of(deviceId) };
        });
    }

    await next(); // Pošleme požadavek dál ke zpracování do Controlleru
});
app.MapControllers();

// Firebase inicializujeme hned při startu, aby chyba v credentials byla vidět v logu okamžitě
// (ne až při první notifikaci). Chyba nesmí shodit zbytek API.
try
{
    app.Services.GetRequiredService<NotificationService>();
}
catch (Exception ex)
{
    app.Logger.LogError(ex, "Firebase initialization failed. Push notifications are unavailable.");
}

// Automatické vytvoření/update schématu v Postgresu
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.Migrate();
}

app.Run();

// Pro integrační testy (WebApplicationFactory).
public partial class Program;
