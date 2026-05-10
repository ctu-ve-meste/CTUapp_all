using CtuApp.Backend.Models;
using CtuApp.Backend.Services;
using CtuApp.Backend.Workers;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
// Povolení starých Windows kódování (pro Kosmas XML feed windows-1250)
System.Text.Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance);
// 1. CORS a Forwarded Headers (nutné pro Docker/Proxy)
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll", policy =>
    {
        policy.AllowAnyOrigin()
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

    c.AddSecurityDefinition("ApiKey", new Microsoft.OpenApi.Models.OpenApiSecurityScheme
    {
        Description = "Zadej svůj API klíč (Hlavička X-Api-Key)",
        In = Microsoft.OpenApi.Models.ParameterLocation.Header,
        Name = "X-Api-Key",
        Type = Microsoft.OpenApi.Models.SecuritySchemeType.ApiKey,
        Scheme = "ApiKeyScheme"
    });

    c.AddSecurityRequirement(new Microsoft.OpenApi.Models.OpenApiSecurityRequirement
    {
        {
            new Microsoft.OpenApi.Models.OpenApiSecurityScheme
            {
                Reference = new Microsoft.OpenApi.Models.OpenApiReference
                {
                    Type = Microsoft.OpenApi.Models.ReferenceType.SecurityScheme,
                    Id = "ApiKey"
                }
            },
            new string[] { }
        }
    });
});

// ZMĚNA: PostgreSQL místo SQLite. 
// Connection string se automaticky mapuje z environment proměnné 'ConnectionStrings__DefaultConnection' v docker-compose.
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(connectionString));

builder.WebHost.UseUrls("http://+:8080");
builder.Services.AddSingleton<NotificationService>();

// Rate Limiting pro ochranu před spamem
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddFixedWindowLimiter("strict", opt =>
    {
        opt.Window = TimeSpan.FromMinutes(1);
        opt.PermitLimit = 10;
        opt.QueueLimit = 0;
    });
});
builder.Services.AddHostedService<CoverCleanupWorker>();
builder.Services.AddHostedService<DataImportDailyWorker>();
builder.Services.AddScoped<BookImportService>();
builder.Services.AddHttpClient<EuromediaDownloadService>(client =>
{
    client.BaseAddress = new Uri("https://vo.knizniweb.cz/");
    client.Timeout = TimeSpan.FromMinutes(10); // Extrémně velký timeout pro gigantické ZIPy
});

builder.Services.AddScoped<EuromediaParserService>();
builder.Services.AddHttpClient<KosmasDownloadService>();
builder.Services.AddScoped<KosmasParserService>();

var app = builder.Build();

app.UseForwardedHeaders();
app.UseCors("AllowAll");
app.UseRateLimiter();
app.UseSwagger();
app.UseSwaggerUI();
app.UseAuthorization();
app.MapControllers();

// Automatické vytvoření schématu v Postgresu
// Automatické vytvoření/update schématu v Postgresu
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

    db.Database.Migrate();
}

app.Run();