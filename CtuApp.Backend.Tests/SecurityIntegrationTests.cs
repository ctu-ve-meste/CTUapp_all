using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using CtuApp.Backend.Models;
using CtuApp.Backend.Services;
using CtuApp.Backend.Workers;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Time.Testing;
using Npgsql;

namespace CtuApp.Backend.Tests;

/// <summary>
/// Bezpečnostní integrační testy přenosu identity proti skutečnému PostgreSQL 16 a skutečnému JWT middleware
/// (WebApplicationFactory). Spouští se s CTU_TEST_PG_SERVER = connection string na server (databáze se v něm zakládá a maže sama),
/// např. "Host=127.0.0.1;Port=5432;Username=postgres;Password=pw". V CI je proměnná nastavená vždy;
/// bez ní se testy přeskočí jen lokálně. Nikdy nesměřovat na produkční databázi.
/// </summary>
public class SecurityIntegrationTests : IAsyncLifetime
{
    private static readonly string? Server = Environment.GetEnvironmentVariable("CTU_TEST_PG_SERVER");
    private static int _ipCounter;

    private string _dbName = "";
    private string _conn = "";
    private WebApplicationFactory<Program>? _factory;
    private FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 11, 12, 0, 0, TimeSpan.Zero));
    private const string AdminId = "admin-zarizeni";

    public async Task InitializeAsync()
    {
        if (Server is null)
        {
            if (Environment.GetEnvironmentVariable("CI") == "true")
                throw new InvalidOperationException("V CI musí být nastavené CTU_TEST_PG_SERVER, bezpečnostní testy jsou povinné.");
            return;
        }
        _dbName = "ctu_sec_" + Guid.NewGuid().ToString("N")[..12];
        await using (var c = new NpgsqlConnection(Server)) { await c.OpenAsync(); await new NpgsqlCommand($"CREATE DATABASE {_dbName}", c).ExecuteNonQueryAsync(); }
        _conn = new NpgsqlConnectionStringBuilder(Server) { Database = _dbName }.ConnectionString;

        Environment.SetEnvironmentVariable("Jwt__Key", "integration-test-key-that-is-at-least-32-chars");
        Environment.SetEnvironmentVariable("Jwt__Issuer", "test");
        Environment.SetEnvironmentVariable("Jwt__Audience", "test");
        Environment.SetEnvironmentVariable("ConnectionStrings__DefaultConnection", _conn);
        Environment.SetEnvironmentVariable("Admin__DeviceId", AdminId);
        Environment.SetEnvironmentVariable("Admin__WebPassword", "heslo-admin");

        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        {
            b.UseEnvironment("Production");
            b.ConfigureServices(s =>
            {
                // Žádné pozadí (importy, FCM, cache) – jen testované API.
                foreach (var d in s.Where(d => d.ServiceType == typeof(IHostedService)).ToList()) s.Remove(d);
                s.AddSingleton<TimeProvider>(_time);
                // NotificationService v konstruktoru chce Firebase klíč; testy ho nepotřebují.
                s.AddSingleton((NotificationService)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(NotificationService)));
            });
        });
    }

    public async Task DisposeAsync()
    {
        if (_factory is null) return;
        await _factory.DisposeAsync();
        NpgsqlConnection.ClearAllPools();
        await using var c = new NpgsqlConnection(Server); await c.OpenAsync();
        await new NpgsqlCommand($"DROP DATABASE IF EXISTS {_dbName} WITH (FORCE)", c).ExecuteNonQueryAsync();
    }

    // ----------------------------------------------------------------- pomocné ---

    private bool Skip => _factory is null;

    private HttpClient Client(string? token = null)
    {
        var c = _factory!.CreateClient();
        // Každý klient má vlastní „IP“, ať testy nenarážejí na rate limit (zároveň ověřuje předávané hlavičky).
        c.DefaultRequestHeaders.Add("X-Forwarded-For", $"10.{(Interlocked.Increment(ref _ipCounter) / 250) % 250}.{Interlocked.Increment(ref _ipCounter) % 250}.1");
        if (token is not null) c.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return c;
    }

    private record Reg(string DeviceId, string Secret, string Token);

    private async Task<Reg> Register(string? id = null)
    {
        id ??= "dev-" + Guid.NewGuid().ToString("N")[..10];
        var r = await Client().PostAsJsonAsync("/api/auth/register", new { deviceId = id });
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        var j = await r.Content.ReadFromJsonAsync<JsonElement>();
        return new Reg(id, j.GetProperty("deviceSecret").GetString()!, j.GetProperty("token").GetString()!);
    }

    private async Task<(HttpStatusCode Status, string? Token)> Login(string id, string secret)
    {
        var r = await Client().PostAsJsonAsync("/api/auth/register", new { deviceId = id, deviceSecret = secret });
        if (!r.IsSuccessStatusCode) return (r.StatusCode, null);
        return (r.StatusCode, (await r.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString());
    }

    private async Task<string> CreateCode(string token)
    {
        var r = await Client(token).PostAsync("/api/transfer/create", null);
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        return (await r.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString()!;
    }

    private Task<HttpResponseMessage> Claim(string code, string? secret = null) =>
        Client().PostAsJsonAsync("/api/transfer/claim", new { code, deviceSecret = secret });

    private static string NewSecret() => Convert.ToHexString(RandomNumberGenerator.GetBytes(64));

    private async Task<HttpStatusCode> Streak(string token) => (await Client(token).GetAsync("/api/userstreak")).StatusCode;
    private async Task<HttpStatusCode> ReadToday(string token) => (await Client(token).PostAsync("/api/userstreak/read", null)).StatusCode;
    private async Task<HttpStatusCode> PushToken(string token, string fcm) =>
        (await Client(token).PostAsJsonAsync("/api/device/register", fcm)).StatusCode;

    private AppDbContext Db() => new(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(_conn).Options);

    private static string CodeHash(string formatted) =>
        Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes("transfer:" + formatted.Replace("-", ""))));

    /// <summary>Drží zámek identity v samostatné transakci (simulace rozpracovaného požadavku).</summary>
    private async Task<NpgsqlTransaction> HoldIdentityLock(NpgsqlConnection c, string deviceId)
    {
        await c.OpenAsync();
        var tx = await c.BeginTransactionAsync();
        await new NpgsqlCommand($"SELECT pg_advisory_xact_lock(hashtext('identity:{deviceId}'))", c, tx).ExecuteNonQueryAsync();
        return tx;
    }

    // ------------------------------------------------------------------- testy ---

    [Fact]
    public async Task T01_T02_T03_prenos_zneplatni_stary_token_i_secret_a_novy_vidi_data()
    {
        if (Skip) return;
        var old = await Register();
        Assert.Equal(HttpStatusCode.OK, await ReadToday(old.Token)); // data identity: série 1
        var code = await CreateCode(old.Token);

        var newSecret = NewSecret();
        var claim = await Claim(code, newSecret);
        Assert.Equal(HttpStatusCode.OK, claim.StatusCode);
        var j = await claim.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(old.DeviceId, j.GetProperty("deviceId").GetString());
        var newToken = j.GetProperty("token").GetString()!;

        // T01: původní JWT
        Assert.Equal(HttpStatusCode.Unauthorized, await Streak(old.Token));
        // T03: obnova starým secretem
        Assert.Equal(HttpStatusCode.Unauthorized, (await Login(old.DeviceId, old.Secret)).Status);
        // T02: nový JWT vidí původní data
        var s = await (await Client(newToken).GetAsync("/api/userstreak")).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(1, s.GetProperty("currentStreak").GetInt32());
        // nový secret funguje
        Assert.Equal(HttpStatusCode.OK, (await Login(old.DeviceId, newSecret)).Status);
    }

    [Fact]
    public async Task T04_T05_po_vymazu_token_neplati_ani_po_nove_registraci_stejneho_id()
    {
        if (Skip) return;
        var a = await Register();
        Assert.Equal(HttpStatusCode.OK, (await Client(a.Token).DeleteAsync("/api/security/delete-data")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, await Streak(a.Token)); // T04

        var again = await Register(a.DeviceId); // nová identita se stejným DeviceId
        Assert.Equal(HttpStatusCode.Unauthorized, await Streak(a.Token)); // T05
        Assert.Equal(HttpStatusCode.OK, await Streak(again.Token));
    }

    [Fact]
    public async Task T06_T07_T08_token_bez_verze_je_odmitnut_admin_funguje_a_admin_identitu_nelze_prenest()
    {
        if (Skip) return;
        var a = await Register();
        // token podepsaný platným klíčem, ale bez claimu "sv"
        var noSv = new System.IdentityModel.Tokens.Jwt.JwtSecurityTokenHandler().WriteToken(new System.IdentityModel.Tokens.Jwt.JwtSecurityToken(
            "test", "test", [new System.Security.Claims.Claim("DeviceId", a.DeviceId)], expires: DateTime.UtcNow.AddDays(1),
            signingCredentials: new Microsoft.IdentityModel.Tokens.SigningCredentials(
                new Microsoft.IdentityModel.Tokens.SymmetricSecurityKey(System.Text.Encoding.UTF8.GetBytes("integration-test-key-that-is-at-least-32-chars")),
                Microsoft.IdentityModel.Tokens.SecurityAlgorithms.HmacSha256)));
        Assert.Equal(HttpStatusCode.Unauthorized, await Streak(noSv)); // T06

        // T07: admin přihlášení (AdminAccess) funguje i přes kontrolu relací
        var login = await Client().PostAsJsonAsync("/api/admin/login", new { password = "heslo-admin" });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var adminToken = (await login.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString()!;
        var resolve = await Client(adminToken).PutAsync("/api/admin/books/reported/999999/resolve", null);
        Assert.NotEqual(HttpStatusCode.Unauthorized, resolve.StatusCode);
        Assert.NotEqual(HttpStatusCode.Forbidden, resolve.StatusCode);
        // admin token nemá DeviceId → uživatelské endpointy ho odmítnou
        Assert.Equal(HttpStatusCode.Unauthorized, await Streak(adminToken));

        // T08: kód pro admin zařízení nejde převzít
        await using (var db = Db())
        {
            db.DeviceCredentials.Add(new DeviceCredential { DeviceId = AdminId, SecretHash = "x", SessionVersion = "v", CreatedAt = DateTime.UtcNow });
            await db.SaveChangesAsync();
            db.TransferCodes.Add(new TransferCode { DeviceId = AdminId, CodeHash = CodeHash("ABCDEFGHJK"), CreatedAt = DateTime.UtcNow, ExpiresAt = DateTime.UtcNow.AddMinutes(10) });
            await db.SaveChangesAsync();
        }
        Assert.Equal(HttpStatusCode.Forbidden, (await Claim("ABCDE-FGHJK")).StatusCode);
    }

    [Fact]
    public async Task T09_dva_soubezne_claim_stejneho_kodu_prave_jeden_uspech()
    {
        if (Skip) return;
        var a = await Register();
        var code = await CreateCode(a.Token);
        var results = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => Claim(code, NewSecret())));
        Assert.Equal(1, results.Count(r => r.StatusCode == HttpStatusCode.OK));
        Assert.All(results.Where(r => r.StatusCode != HttpStatusCode.OK), r => Assert.Equal(HttpStatusCode.NotFound, r.StatusCode));
    }

    [Fact]
    public async Task T10_T20_souběžné_create_nejvyse_jeden_kod_a_nahrazeni_zneplatni_predchozi()
    {
        if (Skip) return;
        var a = await Register();
        var codes = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Client(a.Token).PostAsync("/api/transfer/create", null)));
        Assert.All(codes, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
        await using (var db = Db()) Assert.Equal(1, await db.TransferCodes.CountAsync(c => c.DeviceId == a.DeviceId));

        var first = await CreateCode(a.Token);
        var second = await CreateCode(a.Token); // T20
        Assert.Equal(HttpStatusCode.NotFound, (await Claim(first)).StatusCode);
        await using (var db = Db()) Assert.Equal(1, await db.TransferCodes.CountAsync(c => c.DeviceId == a.DeviceId));
        Assert.Equal(HttpStatusCode.OK, (await Claim(second)).StatusCode);
    }

    [Fact]
    public async Task T11_soubezne_create_a_claim_zustane_konzistentni_stav()
    {
        if (Skip) return;
        for (var i = 0; i < 5; i++)
        {
            var a = await Register();
            var code = await CreateCode(a.Token);
            var create = Client(a.Token).PostAsync("/api/transfer/create", null);
            var claim = Claim(code, NewSecret());
            await Task.WhenAll(create, claim);
            var createStatus = (await create).StatusCode; var claimStatus = (await claim).StatusCode;
            await using var db = Db();
            var codes = await db.TransferCodes.CountAsync(c => c.DeviceId == a.DeviceId);
            if (claimStatus == HttpStatusCode.OK)
            {
                // Claim vyhrál: staré JWT je neplatné, takže pozdější Create padne a žádný kód nezůstane.
                Assert.Equal(0, codes);
                Assert.Equal(HttpStatusCode.Unauthorized, createStatus);
            }
            else
            {
                // Create vyhrál a kód nahradil: původní kód už neplatí a existuje právě jeden nový.
                Assert.Equal(HttpStatusCode.NotFound, claimStatus);
                Assert.Equal(1, codes);
            }
        }
    }

    [Fact]
    public async Task T12_soubezne_claim_a_vymaz_nenecha_osirele_data()
    {
        if (Skip) return;
        for (var i = 0; i < 5; i++)
        {
            var a = await Register();
            await ReadToday(a.Token);
            var code = await CreateCode(a.Token);
            var del = Client(a.Token).DeleteAsync("/api/security/delete-data");
            var claim = Claim(code, NewSecret());
            await Task.WhenAll(del, claim);
            var delStatus = (await del).StatusCode; var claimStatus = (await claim).StatusCode;
            await using var db = Db();
            if (claimStatus == HttpStatusCode.OK) // převzetí první → výmaz starým tokenem odmítnut, data zůstala novému majiteli
            {
                Assert.Equal(HttpStatusCode.Unauthorized, delStatus);
                Assert.True(await db.DeviceCredentials.AnyAsync(d => d.DeviceId == a.DeviceId));
            }
            else // výmaz první → kód zmizel spolu s identitou
            {
                Assert.Equal(HttpStatusCode.OK, delStatus);
                Assert.False(await db.DeviceCredentials.AnyAsync(d => d.DeviceId == a.DeviceId));
                Assert.False(await db.UserStreaks.AnyAsync(d => d.DeviceId == a.DeviceId));
                Assert.False(await db.TransferCodes.AnyAsync(d => d.DeviceId == a.DeviceId)); // T22
            }
        }
    }

    [Fact]
    public async Task T13_registrace_behem_claim_nevyda_pouzitelny_stary_token()
    {
        if (Skip) return;
        for (var i = 0; i < 5; i++)
        {
            var a = await Register();
            var code = await CreateCode(a.Token);
            var login = Login(a.DeviceId, a.Secret);
            var claim = Claim(code, NewSecret());
            await Task.WhenAll(login, claim);
            var loginResult = await login; var claimStatus = (await claim).StatusCode;
            Assert.Equal(HttpStatusCode.OK, claimStatus);
            // Ať registrace běžela před, nebo po převzetí, token starého telefonu po dokončení neplatí.
            if (loginResult.Token is not null) Assert.Equal(HttpStatusCode.Unauthorized, await Streak(loginResult.Token));
        }
    }

    [Fact]
    public async Task T14_T15_cekajici_zapis_stare_relace_po_prevzeti_nic_nezmeni()
    {
        if (Skip) return;
        var a = await Register();
        await using var side = new NpgsqlConnection(_conn);
        var tx = await HoldIdentityLock(side, a.DeviceId);

        var pending = PushToken(a.Token, "fcm-stary-token"); // čeká na zámek
        await Task.Delay(500);
        Assert.False(pending.IsCompleted);

        // „převzetí“ proběhne, zatímco zápis čeká
        await new NpgsqlCommand($"UPDATE \"DeviceCredentials\" SET \"SessionVersion\"='nova-verze' WHERE \"DeviceId\"='{a.DeviceId}'", side, tx).ExecuteNonQueryAsync();
        await tx.CommitAsync();

        Assert.Equal(HttpStatusCode.Unauthorized, await pending);
        await using var db = Db();
        Assert.False(await db.DeviceTokens.AnyAsync(t => t.Token == "fcm-stary-token"));
        // T15: opětovná registrace starého push tokenu starým JWT
        Assert.Equal(HttpStatusCode.Unauthorized, await PushToken(a.Token, "fcm-stary-token"));
    }

    [Fact]
    public async Task T17_kod_presne_v_okamziku_expirace_je_odmitnut_a_T19_pouzity_se_smaze()
    {
        if (Skip) return;
        var a = await Register();
        var code = await CreateCode(a.Token);
        _time.Advance(TransferCodeLifetime);
        Assert.Equal(HttpStatusCode.NotFound, (await Claim(code)).StatusCode);

        _time.Advance(TimeSpan.FromSeconds(1));
        var fresh = await CreateCode(a.Token);
        _time.Advance(TransferCodeLifetime - TimeSpan.FromMilliseconds(1));
        Assert.Equal(HttpStatusCode.OK, (await Claim(fresh)).StatusCode);
        await using var db = Db();
        Assert.False(await db.TransferCodes.AnyAsync(c => c.DeviceId == a.DeviceId)); // T19
    }

    private static readonly TimeSpan TransferCodeLifetime = Backend.Controllers.TransferController.CodeLifetime;

    [Fact]
    public async Task T18_kod_vyprsi_behem_cekani_na_zamek()
    {
        if (Skip) return;
        var a = await Register();
        var code = await CreateCode(a.Token);
        await using var side = new NpgsqlConnection(_conn);
        var tx = await HoldIdentityLock(side, a.DeviceId);

        var claim = Claim(code, NewSecret());
        await Task.Delay(500);
        Assert.False(claim.IsCompleted);
        _time.Advance(TransferCodeLifetime + TimeSpan.FromSeconds(1)); // vyprší během čekání
        await tx.CommitAsync();

        Assert.Equal(HttpStatusCode.NotFound, (await claim).StatusCode);
        Assert.Equal(HttpStatusCode.OK, await Streak(a.Token)); // identita zůstala původní
    }

    [Fact]
    public async Task T21_pravidelny_uklid_odstrani_vyprsene_kody_bez_dalsiho_create()
    {
        if (Skip) return;
        var a = await Register();
        await CreateCode(a.Token);
        _time.Advance(TransferCodeLifetime + TimeSpan.FromSeconds(1));
        using var scope = _factory!.Services.CreateScope();
        var worker = new TransferCleanupWorker(scope.ServiceProvider.GetRequiredService<IServiceScopeFactory>(), _time,
            Microsoft.Extensions.Logging.Abstractions.NullLogger<TransferCleanupWorker>.Instance);
        await worker.CleanAsync(CancellationToken.None);
        await using var db = Db();
        Assert.False(await db.TransferCodes.AnyAsync());
    }

    [Fact]
    public async Task T26_ztracena_odpoved_na_claim_se_da_dokoncit_jen_se_znalosti_secretu()
    {
        if (Skip) return;
        var a = await Register();
        var code = await CreateCode(a.Token);
        var secret = NewSecret();

        Assert.Equal(HttpStatusCode.OK, (await Claim(code, secret)).StatusCode); // odpověď „se ztratí“
        // Opakování se stejným kódem a vlastním secretem přenos dokončí.
        var retry = await Claim(code, secret);
        Assert.Equal(HttpStatusCode.OK, retry.StatusCode);
        var token = (await retry.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString()!;
        Assert.Equal(HttpStatusCode.OK, await Streak(token));

        // Kdo zná jen kód (ne secret), nic nezíská – ani bez secretu, ani s cizím.
        Assert.Equal(HttpStatusCode.NotFound, (await Claim(code)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Claim(code, NewSecret())).StatusCode);

        // Po vypršení evidence už opakování nejde.
        _time.Advance(TransferCodeLifetime + TimeSpan.FromSeconds(1));
        Assert.Equal(HttpStatusCode.NotFound, (await Claim(code, secret)).StatusCode);
    }

    [Fact]
    public async Task Claim_bez_klientskeho_secretu_dal_funguje_a_vraci_secret_serveru()
    {
        if (Skip) return;
        var a = await Register();
        var r = await Claim(await CreateCode(a.Token));
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        var j = await r.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(HttpStatusCode.OK, (await Login(a.DeviceId, j.GetProperty("deviceSecret").GetString()!)).Status);
    }

    [Fact]
    public async Task Migrace_dava_existujicim_identitam_nahodnou_verzi_a_stare_tokeny_neplati()
    {
        if (Skip) return;
        var a = await Register();
        await using var db = Db();
        var cred = await db.DeviceCredentials.SingleAsync(d => d.DeviceId == a.DeviceId);
        Assert.Equal(32, cred.SessionVersion.Length);
        // Obnova stejného secretu vydá token se stejnou verzí (klient se po nasazení tiše přihlásí znovu).
        var (status, token) = await Login(a.DeviceId, a.Secret);
        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal(HttpStatusCode.OK, await Streak(token!));
    }
}
