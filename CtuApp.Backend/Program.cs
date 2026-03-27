using CtuApp.Backend.Models;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using CtuApp.Backend.Services;
using Microsoft.AspNetCore.RateLimiting;
using System.Threading.RateLimiting;
var builder = WebApplication.CreateBuilder(args);

// 1. Definice politiky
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
    // Tady by se měly specifikovat sítě, ale pro začátek to nechej takto
    options.KnownNetworks.Clear();
    options.KnownProxies.Clear();
});

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new Microsoft.OpenApi.Models.OpenApiInfo { Title = "CtuApp API", Version = "v1" });

    // Definice zabezpečení
    c.AddSecurityDefinition("ApiKey", new Microsoft.OpenApi.Models.OpenApiSecurityScheme
    {
        Description = "Zadej svůj API klíč do pole níže (Hlavička X-Api-Key)",
        In = Microsoft.OpenApi.Models.ParameterLocation.Header,
        Name = "X-Api-Key",
        Type = Microsoft.OpenApi.Models.SecuritySchemeType.ApiKey,
        Scheme = "ApiKeyScheme"
    });

    // Požadavek na zabezpečení pro všechny endpointy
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
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlite("Data Source=db_data/ctu_v_meste.db;Cache=Shared"));
builder.WebHost.UseUrls("http://+:8080");
builder.Services.AddSingleton<NotificationService>();
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddFixedWindowLimiter("strict", opt =>
    {
        opt.Window = TimeSpan.FromMinutes(1);
        opt.PermitLimit = 10; // Maximálně 10 požadavků za minutu
        opt.QueueLimit = 0;
    });
});
var app = builder.Build();

// 2. AKTIVACE (Tohle ti tam chybělo!)
app.UseForwardedHeaders();
// Musí to být PŘED MapControllers
app.UseCors("AllowAll");
app.UseRateLimiter();
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(); 
}

// 3. TOTO ZAKOMENTUJ (Pro testování na IP adrese bez certifikátu)
// app.UseHttpsRedirection(); 

app.UseAuthorization();
app.MapControllers();
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.EnsureCreated(); // Pojistka, že DB existuje

    /*if (!db.Akce.Any())
    {
        db.Akce.AddRange(
            new Akce
            {
                Nazev = "ČtuX",
                Popis = "Pozvali jsme na jedno místo 9 čtenářek a čtenářů.\r\nKaždý a každá z nich bude mít 15 minut na to:\r\n- aby Vás nadchl(a) pro čtení\r\n- ukázal(a) vlastní cestu čtenářským lesem\r\n- inspiroval(a) k přečtení svých oblíbených titulů.",
                Obrazek = "https://drive.google.com/thumbnail?id=1_j-l0XBIUj7qm2mpjwOuyK2Y8ZOwnLnj&sz=w800",
                WebUrl = "https://sites.google.com/view/ctu-ve-meste/ctux",
                Lat = 49.679408,
                Lng = 18.353542,
                Datum = new DateTime(2026, 1, 24),
                Rocnik = "3"
            },
            new Akce()
            {
                Nazev = "Čtení Lysé hoře",
                Popis = "Od 17:00 na Modré lávce přes Ostravici (k OC Frýda) otočeni směrem ke krásnému beskydskému obzoru, který neodmyslitelně patří k našemu městu, budeme číst, recitovat a klidně i zpívat poctu královské Lysé hoře. Přineste si s sebou svou oblíbenou báseň či jakýkoliv text, který budete chtít přečíst.",
                Obrazek = "https://drive.google.com/thumbnail?id=1-vOBW9F6GwTTj6AawekIsd5sSIwbUD60&sz=w800",
                WebUrl = "https://sites.google.com/view/ctu-ve-meste/fr%C3%BDdek-m%C3%ADstek/uplynul%C3%A9-akce/%C4%8Dten%C3%AD-lys%C3%A9-ho%C5%99e?authuser=0",
                Lat = 49.6813050,
                Lng = 18.3452011,
                Datum = new DateTime(2025, 4, 29),
                Rocnik = "2"
            },
            new Akce()
            {
                Nazev = "Čtu si v autobusi",
                Popis = "Čtenářská jízda z Místku do Frýdku a zpět za účasti čtenářů a knih. Během čekání na zpáteční jízdu se můžete schovat do parku či spřátelené kavárny",
                Obrazek = "https://drive.google.com/thumbnail?id=15-Z1YRSMZ7DRJONTPM9eqyt1XUAOcvHS&sz=w800",
                WebUrl = "https://sites.google.com/view/ctu-ve-meste/fr%C3%BDdek-m%C3%ADstek/uplynul%C3%A9-akce/%C4%8Dtu-si-v-autobusi?authuser=0",
                Lat = 49.6690244,
                Lng = 18.3480775,
                Datum = new DateTime(2024, 9, 5),
                Rocnik = "1"
            }
        );
        db.SaveChanges();
    }*/
}
app.Run();
