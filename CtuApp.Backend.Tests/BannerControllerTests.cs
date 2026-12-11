using CtuApp.Backend.Controllers;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Time.Testing;

namespace CtuApp.Backend.Tests;

public class BannerControllerTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "banner-" + Guid.NewGuid().ToString("N"));
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 11, 12, 0, 0, TimeSpan.Zero));

    private BannerController NewController() => new(_time, new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?> { ["Banner:Path"] = Path.Combine(_dir, "banner.json") })
        .Build());

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
    }

    [Fact]
    public async Task Bez_banneru_vraci_204()
    {
        var result = await NewController().Get(CancellationToken.None);
        Assert.IsType<NoContentResult>(result.Result);
    }

    [Fact]
    public async Task Ulozeny_banner_se_vrati_a_po_smazani_zmizi()
    {
        var put = await NewController().Put(new BannerUpsertDto("  Ahoj čtenáři  ", "https://ctuvemeste.cz", null, null), CancellationToken.None);
        Assert.IsType<OkObjectResult>(put);

        var get = await NewController().Get(CancellationToken.None);
        Assert.Equal("Ahoj čtenáři", get.Value!.Text);

        await NewController().Delete(CancellationToken.None);
        var after = await NewController().Get(CancellationToken.None);
        Assert.IsType<NoContentResult>(after.Result);
    }

    [Fact]
    public async Task Banner_mimo_platnost_se_nezobrazi()
    {
        await NewController().Put(new BannerUpsertDto("Zítra", null, _time.GetUtcNow().AddDays(1), null), CancellationToken.None);
        var before = await NewController().Get(CancellationToken.None);
        Assert.IsType<NoContentResult>(before.Result);

        _time.Advance(TimeSpan.FromDays(2));
        var later = await NewController().Get(CancellationToken.None);
        Assert.Equal("Zítra", later.Value!.Text);
    }

    [Theory]
    [InlineData("", null)]
    [InlineData("Text", "javascript:alert(1)")]
    [InlineData("Text", "ctuvemeste.cz")]
    public async Task Neplatny_vstup_je_400(string text, string? url)
    {
        var result = await NewController().Put(new BannerUpsertDto(text, url, null, null), CancellationToken.None);
        Assert.IsType<BadRequestObjectResult>(result);
    }

    [Fact]
    public async Task Kazde_ulozeni_ma_nove_id()
    {
        var a = Assert.IsType<BannerDto>(Assert.IsType<OkObjectResult>(
            await NewController().Put(new BannerUpsertDto("A", null, null, null), CancellationToken.None)).Value);
        var b = Assert.IsType<BannerDto>(Assert.IsType<OkObjectResult>(
            await NewController().Put(new BannerUpsertDto("A", null, null, null), CancellationToken.None)).Value);
        Assert.NotEqual(a.Id, b.Id);
    }
}
