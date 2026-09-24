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
using Polly;
using Polly.Extensions.Http;

var builder = WebApplication.CreateBuilder(args);

var jwtKeyValue = builder.Configuration["Jwt:Key"];
/*if (string.IsNullOrEmpty(jwtKeyValue) || jwtKeyValue.Length < 32)
{
    throw new InvalidOperationException("Jwt:Key musí být nastaven a mít alespoň 32 znaků.");
}*/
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

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownNetworks.Clear();
    options.KnownProxies.Clear();
});

builder.Services.AddControllers();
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
    options.AddFixedWindowLimiter("strict", opt =>
    {
        opt.Window = TimeSpan.FromMinutes(1);
        opt.PermitLimit = 10;
        opt.QueueLimit = 0;
    });
});
// ------------------------------

builder.Services.AddHostedService<CoverCleanupWorker>();
builder.Services.AddHostedService<DataImportDailyWorker>();
builder.Services.AddHostedService<StreakFreezeBackgroundService>();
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

builder.Services.AddMemoryCache();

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
    });
builder.WebHost.UseSentry(o =>
{
    o.Dsn = Environment.GetEnvironmentVariable("SENTRY_DSN") ?? "";
    o.Environment = builder.Environment.EnvironmentName.ToLower();
    o.TracesSampleRate = 1.0;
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
            scope.User = new Sentry.SentryUser { Id = deviceId };
        });
    }

    await next(); // Pošleme požadavek dál ke zpracování do Controlleru
});

app.UseStaticFiles();
app.MapControllers();

// Automatické vytvoření/update schématu v Postgresu
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.Migrate();
}

app.Run();