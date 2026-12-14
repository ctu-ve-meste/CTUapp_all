using System.Security.Claims;
using CtuApp.Backend.Controllers;
using CtuApp.Backend.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Time.Testing;

namespace CtuApp.Backend.Tests;

public class TransferControllerTests
{
    private const string Device = "stary-telefon";
    private readonly string _dbName = Guid.NewGuid().ToString();
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 11, 12, 0, 0, TimeSpan.Zero));

    private AppDbContext NewDb() => new(new DbContextOptionsBuilder<AppDbContext>()
        .UseInMemoryDatabase(_dbName)
        .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
        .Options);

    private TransferController NewController(AppDbContext db) => new(db, new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Jwt:Key"] = "0123456789012345678901234567890123456789",
            ["Jwt:Issuer"] = "test",
            ["Jwt:Audience"] = "test",
        }).Build(), _time)
    {
        ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("DeviceId", Device), new Claim("sv", "v1")], "test")),
            },
        },
    };

    private async Task SeedDevice()
    {
        await using var db = NewDb();
        db.DeviceCredentials.Add(new DeviceCredential { DeviceId = Device, SecretHash = "stary-hash", SessionVersion = "v1", CreatedAt = DateTime.UtcNow });
        db.DeviceTokens.Add(new DeviceToken { DeviceId = Device, Token = "fcm-stary" });
        await db.SaveChangesAsync();
    }

    private async Task<string> CreateCode()
    {
        await using var db = NewDb();
        var ok = Assert.IsType<OkObjectResult>(await NewController(db).Create(CancellationToken.None));
        return Assert.IsType<TransferCodeDto>(ok.Value).Code;
    }

    private async Task<IActionResult> Claim(string? code)
    {
        await using var db = NewDb();
        return await NewController(db).Claim(new TransferClaimDto(code), CancellationToken.None);
    }

    [Fact]
    public async Task Kod_ma_tvar_XXXXX_XXXXX_a_nepouziva_zaměnitelné_znaky()
    {
        await SeedDevice();
        var code = await CreateCode();
        Assert.Matches("^[A-Z2-9]{5}-[A-Z2-9]{5}$", code);
        Assert.DoesNotMatch("[01OILUV]", code);
    }

    [Fact]
    public async Task Prevzeti_vrati_stejne_DeviceId_novy_secret_a_smaze_stare_push_tokeny()
    {
        await SeedDevice();
        var code = await CreateCode();

        var result = Assert.IsType<OkObjectResult>(await Claim(code.ToLowerInvariant().Replace("-", " ")));
        var dto = Assert.IsType<TransferClaimResult>(result.Value);
        Assert.Equal(Device, dto.DeviceId);
        Assert.False(string.IsNullOrEmpty(dto.DeviceSecret));
        Assert.False(string.IsNullOrEmpty(dto.Token));

        await using var db = NewDb();
        Assert.NotEqual("stary-hash", (await db.DeviceCredentials.SingleAsync()).SecretHash);
        Assert.Empty(db.DeviceTokens);
    }

    [Fact]
    public async Task Kod_jde_pouzit_jen_jednou()
    {
        await SeedDevice();
        var code = await CreateCode();
        Assert.IsType<OkObjectResult>(await Claim(code));
        Assert.IsType<NotFoundObjectResult>(await Claim(code));
    }

    [Fact]
    public async Task Kod_po_15_minutach_vyprsi()
    {
        await SeedDevice();
        var code = await CreateCode();
        _time.Advance(TransferController.CodeLifetime + TimeSpan.FromSeconds(1));
        Assert.IsType<NotFoundObjectResult>(await Claim(code));
    }

    [Fact]
    public async Task Novy_kod_zneplatni_predchozi()
    {
        await SeedDevice();
        var first = await CreateCode();
        var second = await CreateCode();
        Assert.IsType<NotFoundObjectResult>(await Claim(first));
        Assert.IsType<OkObjectResult>(await Claim(second));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("ABC")]
    [InlineData("0000000000")]
    public async Task Spatny_tvar_kodu_je_400(string? code)
    {
        await SeedDevice();
        Assert.IsType<BadRequestObjectResult>(await Claim(code));
    }

    [Fact]
    public async Task Nahodny_kod_nenajde_nic()
    {
        await SeedDevice();
        Assert.IsType<NotFoundObjectResult>(await Claim("ABCDE-FGHJK"));
    }
}
