using CtuApp.Backend.Services;

namespace CtuApp.Backend.Tests;

public class StreakRulesTests
{
    private static DateOnly D(int y, int m, int d) => new(y, m, d);
    private static DateTimeOffset Utc(int y, int mo, int d, int h, int mi) => new(y, mo, d, h, mi, 0, TimeSpan.Zero);

    // ---------- Den čtení v Europe/Prague ----------

    [Theory]
    // Zima (SEČ, UTC+1): 23:30 UTC = 0:30 dalšího dne u nás
    [InlineData(2026, 12, 5, 23, 30, 2026, 12, 6)]
    [InlineData(2026, 12, 5, 22, 59, 2026, 12, 5)]
    [InlineData(2026, 12, 5, 23, 0, 2026, 12, 6)]
    // Léto (SELČ, UTC+2): 22:30 UTC = 0:30 dalšího dne
    [InlineData(2026, 7, 10, 22, 30, 2026, 7, 11)]
    [InlineData(2026, 7, 10, 21, 59, 2026, 7, 10)]
    // Přechod na letní čas 29. 3. 2026 (2:00 → 3:00)
    [InlineData(2026, 3, 28, 23, 30, 2026, 3, 29)]
    [InlineData(2026, 3, 29, 0, 59, 2026, 3, 29)]
    [InlineData(2026, 3, 29, 1, 0, 2026, 3, 29)]
    [InlineData(2026, 3, 29, 21, 59, 2026, 3, 29)]
    [InlineData(2026, 3, 29, 22, 0, 2026, 3, 30)]
    // Přechod na zimní čas 25. 10. 2026 (3:00 → 2:00)
    [InlineData(2026, 10, 24, 22, 0, 2026, 10, 25)]
    [InlineData(2026, 10, 25, 0, 30, 2026, 10, 25)]
    [InlineData(2026, 10, 25, 1, 30, 2026, 10, 25)]
    [InlineData(2026, 10, 25, 22, 59, 2026, 10, 25)]
    [InlineData(2026, 10, 25, 23, 0, 2026, 10, 26)]
    public void LocalDay_je_prazsky_kalendarni_den(int y, int mo, int d, int h, int mi, int ey, int em, int ed)
    {
        Assert.Equal(D(ey, em, ed), StreakRules.LocalDay(Utc(y, mo, d, h, mi)));
    }

    [Fact]
    public void Uloženy_den_je_pulnoc_UTC_a_vraci_se_stejny()
    {
        var stored = StreakRules.ToStored(D(2026, 12, 6));
        Assert.Equal(new DateTime(2026, 12, 6, 0, 0, 0, DateTimeKind.Utc), stored);
        Assert.Equal(DateTimeKind.Utc, stored.Kind);
        Assert.Equal(D(2026, 12, 6), StreakRules.FromStored(stored));
    }

    // ---------- Čtení ----------

    [Fact]
    public void Novy_uzivatel_prvni_cteni_da_serii_1_a_necha_kapku()
    {
        var today = D(2026, 12, 6);
        var s = StreakRules.Read(StreakRules.NewUser(today), today);
        Assert.Equal(new StreakState(1, 1, today), s);
    }

    [Fact]
    public void Cteni_den_po_dni_zvysuje_serii()
    {
        var s = new StreakState(3, 1, D(2026, 12, 5));
        Assert.Equal(new StreakState(4, 1, D(2026, 12, 6)), StreakRules.Read(s, D(2026, 12, 6)));
    }

    [Fact]
    public void Vic_cteni_za_den_nic_nemeni()
    {
        var today = D(2026, 12, 6);
        var once = StreakRules.Read(new StreakState(3, 1, D(2026, 12, 5)), today);
        var twice = StreakRules.Read(once, today);
        var thrice = StreakRules.Read(twice, today);
        Assert.Equal(once, twice);
        Assert.Equal(once, thrice);
    }

    [Fact]
    public void Ulozeny_den_v_budoucnosti_se_neprepise()
    {
        var s = new StreakState(3, 1, D(2026, 12, 7));
        Assert.Equal(s, StreakRules.Read(s, D(2026, 12, 6)));
    }

    [Theory]
    // mezera, kapky před → série, kapky po čtení
    [InlineData(1, 1, 6, 0)]   // 1 zmeškaný den, 1 kapka → pokračuje
    [InlineData(1, 2, 6, 1)]
    [InlineData(2, 2, 6, 0)]
    [InlineData(2, 3, 6, 1)]
    [InlineData(3, 3, 6, 0)]
    [InlineData(1, 0, 1, 0)]   // bez kapek → nová série
    [InlineData(2, 1, 1, 1)]   // kapky nestačí → nová série, kapky zůstanou  
    [InlineData(3, 2, 1, 2)]
    public void Zmeskane_dny_spotrebuji_jen_nutne_kapky_a_pri_nedostatku_zadne(int missed, int freezes, int expStreak, int expFreezes)
    {
        var today = D(2026, 12, 10);
        var s = new StreakState(5, freezes, today.AddDays(-missed - 1));
        var r = StreakRules.Read(s, today);
        Assert.Equal(expStreak, r.Streak);
        Assert.Equal(expFreezes, r.Freezes);
        Assert.Equal(today, r.LastReadDay);
    }

    [Fact]
    public void Kazdy_50_den_prida_kapku()
    {
        var s = new StreakState(49, 0, D(2026, 12, 5));
        var r = StreakRules.Read(s, D(2026, 12, 6));
        Assert.Equal(50, r.Streak);
        Assert.Equal(1, r.Freezes);

        var r2 = StreakRules.Read(r, D(2026, 12, 7));
        Assert.Equal(51, r2.Streak);
        Assert.Equal(1, r2.Freezes);
    }

    [Fact]
    public void Kapka_ziskana_na_50_dni_se_nepricte_dvakrat_pri_opakovanem_cteni()
    {
        var s = StreakRules.Read(new StreakState(49, 0, D(2026, 12, 5)), D(2026, 12, 6));
        Assert.Equal(1, StreakRules.Read(s, D(2026, 12, 6)).Freezes);
    }

    // ---------- Projekce (GET) ----------

    [Fact]
    public void Projekce_kapky_neodecita_jen_ukaze_jestli_serie_zije()
    {
        var s = new StreakState(5, 2, D(2026, 12, 5));
        Assert.Equal(s, StreakRules.Project(s, D(2026, 12, 5)));               // dnes četl
        Assert.Equal(s, StreakRules.Project(s, D(2026, 12, 6)));               // včera četl, dnes ještě ne
        Assert.Equal(s, StreakRules.Project(s, D(2026, 12, 7)));               // 1 zmeškaný den, kapky se neodečítají
        Assert.Equal(s, StreakRules.Project(s, D(2026, 12, 8)));               // 2 zmeškané dny = přesně 2 kapky
        Assert.Equal(new StreakState(0, 2, D(2026, 12, 5)), StreakRules.Project(s, D(2026, 12, 9))); // nestačí → série 0, kapky zůstanou
    }

    [Fact]
    public void Projekce_skoncene_serie_nemeni_kapky()
    {
        var s = new StreakState(0, 1, D(2026, 11, 1));
        Assert.Equal(s, StreakRules.Project(s, D(2026, 12, 6)));
    }

    // ---------- Noc (upozornění) ----------

    [Fact]
    public void Noc_po_dni_s_ctenim_nic()
    {
        var s = new StreakState(5, 1, D(2026, 12, 5));
        Assert.Equal(NightlyOutcome.None, StreakRules.Nightly(s, D(2026, 12, 6), out _));
    }

    [Fact]
    public void Noc_po_zmeskanem_dni_s_kapkou_pouzije_kapku()
    {
        var s = new StreakState(5, 1, D(2026, 12, 4)); // 5. 12. nečetl, noc na 6. 12.
        Assert.Equal(NightlyOutcome.FreezeUsed, StreakRules.Nightly(s, D(2026, 12, 6), out var after));
        Assert.Equal(new StreakState(5, 0, D(2026, 12, 4)), after); // zbývající kapky po pokrytí mezery (nezapisuje se)
    }

    [Fact]
    public void Dalsi_noc_bez_kapek_serie_skonci_a_pak_uz_se_nic_neposila()
    {
        var s = new StreakState(5, 1, D(2026, 12, 4));
        Assert.Equal(NightlyOutcome.StreakLost, StreakRules.Nightly(s, D(2026, 12, 7), out var after));
        Assert.Equal(0, after.Streak);
        Assert.Equal(NightlyOutcome.None, StreakRules.Nightly(s, D(2026, 12, 8), out _));
    }

    [Fact]
    public void Regrese_kapka_se_nestrhne_dvakrat()
    {
        // Dřív: noční worker strhl kapku (1 → 0), ale nechal lastReadDay; další „Čtu“ pak zmeškaný den
        // počítalo znovu, kapky nestačily a série spadla na 1.
        var s = new StreakState(5, 1, D(2026, 12, 4));
        StreakRules.Nightly(s, D(2026, 12, 6), out _); // noc nic neukládá
        var r = StreakRules.Read(s, D(2026, 12, 6));
        Assert.Equal(new StreakState(6, 0, D(2026, 12, 6)), r);
    }

    // ---------- Plánování nočního běhu ----------

    [Theory]
    [InlineData("2026-12-05T12:00:00Z", "2026-12-05T23:05:00Z")] // zima: 0:05 SEČ = 23:05 UTC
    [InlineData("2026-12-05T23:05:00Z", "2026-12-06T23:05:00Z")] // přesně v čase běhu → až další den
    [InlineData("2026-07-10T12:00:00Z", "2026-07-10T22:05:00Z")] // léto: 0:05 SELČ = 22:05 UTC
    [InlineData("2026-03-28T23:06:00Z", "2026-03-29T22:05:00Z")] // noc přechodu na letní čas
    [InlineData("2026-10-24T23:00:00Z", "2026-10-25T23:05:00Z")] // noc přechodu na zimní čas
    public void Nocni_beh_je_v_0_05_prazskeho_casu(string now, string expected)
    {
        Assert.Equal(DateTimeOffset.Parse(expected), StreakRules.NextNightlyRunUtc(DateTimeOffset.Parse(now)));
    }

    [Fact]
    public void FrozenDays_jsou_zmeskane_dny_pokryte_kapkami()
    {
        var s = new StreakState(5, 2, D(2026, 12, 5));
        Assert.Equal([D(2026, 12, 6), D(2026, 12, 7)], StreakRules.FrozenDays(s, D(2026, 12, 8)));
        Assert.Empty(StreakRules.FrozenDays(s, D(2026, 12, 6)));            // nic nezmeškal
        Assert.Empty(StreakRules.FrozenDays(s, D(2026, 12, 9)));            // 3 dny > 2 kapky: série začne znovu
        Assert.Empty(StreakRules.FrozenDays(s with { Streak = 0 }, D(2026, 12, 8)));
    }
}
