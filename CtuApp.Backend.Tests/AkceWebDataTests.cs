using CtuApp.Backend.Controllers;
using CtuApp.Backend.Models;
using CtuApp.Backend.Services;

namespace CtuApp.Backend.Tests;

public class AkceWebDataTests
{
    private static Akce Row(string? url = null, string? slug = null) => new() { Nazev = "A", WebUrl = url ?? "", Slug = slug };

    [Fact]
    public void Stara_akce_ma_vsechny_nove_udaje_neznama()
    {
        var a = Row();
        Assert.Null(a.ProDeti);
        Assert.Null(a.Zdarma);   // neznámé není „zdarma“
        Assert.Null(a.Vstupne);
        Assert.Null(a.ProDospele);
    }

    [Fact]
    public void Chybejici_hodnota_neprepise_znamou()
    {
        var a = Row();
        AkceWebData.Apply(a, "x", true, true, null, "Pro rodiny", false);
        AkceWebData.Apply(a, null, null, null, null, null, null); // starý admin nástroj nic neposílá
        Assert.True(a.ProDeti);
        Assert.True(a.Zdarma);
        Assert.Equal("Pro rodiny", a.ProKoho);
        Assert.Equal("x", a.Slug);
    }

    [Fact]
    public void Vstupne_vyrobi_placenou_akci_i_kdyz_prislo_zdarma_true()
    {
        var a = Row();
        AkceWebData.Apply(a, "x", null, true, "50 Kč", null, null);
        Assert.False(a.Zdarma);
        Assert.Equal("50 Kč", a.Vstupne);
    }

    [Fact]
    public void Zdarma_smaze_text_vstupneho()
    {
        var a = Row();
        a.Vstupne = "50 Kč"; a.Zdarma = false;
        AkceWebData.Apply(a, "x", null, true, null, null, null);
        Assert.True(a.Zdarma);
        Assert.Null(a.Vstupne);
    }

    [Theory]
    [InlineData("https://www.ctuvemeste.cz/akce/medove-cteni-2026/", "medove-cteni-2026")]
    [InlineData("https://ctu-ve-meste.github.io/web/akce/medove-cteni-2026", "medove-cteni-2026")]
    [InlineData("https://example.com/", null)]
    [InlineData("", null)]
    public void Slug_z_adresy(string url, string? expected) => Assert.Equal(expected, AkceWebData.SlugFromUrl(url));

    [Fact]
    public void Import_doplni_podle_slugu_i_adresy_a_nezaklada_nove()
    {
        var bySlug = Row(slug: "a-2026");
        var byUrl = Row(url: "https://www.ctuvemeste.cz/akce/b-2026/");
        var legacy = Row(url: "https://example.com/nic");
        var rows = new List<Akce> { bySlug, byUrl, legacy };

        var result = AkceWebData.Import(rows, new[]
        {
            new AkceWebDto("a-2026", null, true, true, null, null, false),
            new AkceWebDto("b-2026", null, false, false, "50 Kč", null, true),
            new AkceWebDto("neexistuje-2026", null, true, true, null, null, false),
        });

        Assert.Equal(2, result.Aktualizovano);
        Assert.Equal(new[] { "neexistuje-2026" }, result.BezProtejsku);
        Assert.Equal(true, bySlug.ProDeti);
        Assert.Equal("b-2026", byUrl.Slug);
        Assert.Equal(false, byUrl.Zdarma);
        Assert.Null(legacy.Zdarma);  // bez protějšku zůstává neznámé
        Assert.Null(legacy.ProDeti);
        Assert.Equal(3, rows.Count);
    }

    [Fact]
    public void Import_s_null_proDeti_neprepise_drive_potvrzene_true()
    {
        var a = Row(slug: "a");
        a.ProDeti = true;
        AkceWebData.Import(new List<Akce> { a }, new[] { new AkceWebDto("a", null, null, true, null, null, null) });
        Assert.True(a.ProDeti);
    }

    [Fact]
    public void Vzor_z_webu_se_nacte_a_importuje_vcetne_neznameho_proDeti()
    {
        // docs/kontrakt/akce.sample.json je shodný s docs/kontrakt/akce.sample.json v repu web
        var json = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "akce.sample.json"));
        var dto = System.Text.Json.JsonSerializer.Deserialize<AkceImportDto>(json,
            new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web))!;
        Assert.Equal(1, dto.Verze);
        Assert.Contains(dto.Akce, a => a.ProDeti is null);
        Assert.Contains(dto.Akce, a => a.Zdarma == false && a.Vstupne is not null);

        var rows = dto.Akce.Select(a => Row(slug: a.Slug)).ToList();
        AkceWebData.Import(rows, dto.Akce);
        Assert.Contains(rows, r => r.ProDeti is null && r.Zdarma == true);   // neuvedené proDeti zůstane null
        Assert.Contains(rows, r => r.Zdarma == false);
    }
}
