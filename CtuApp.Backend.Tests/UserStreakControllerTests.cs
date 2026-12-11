using System.Security.Claims;
using CtuApp.Backend.Controllers;
using CtuApp.Backend.Models;
using CtuApp.Backend.Services;
using CtuApp.Backend.Workers;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Time.Testing;

namespace CtuApp.Backend.Tests;

public class UserStreakControllerTests
{
    private const string Device = "test-device";
    private readonly string _dbName = Guid.NewGuid().ToString();
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 5, 0, 0, 0, TimeSpan.Zero));

    private AppDbContext NewDb() => new(new DbContextOptionsBuilder<AppDbContext>()
        .UseInMemoryDatabase(_dbName)
        .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
        .Options);

    private UserStreakController NewController(AppDbContext db)
    {
        if (!db.DeviceCredentials.Any(d => d.DeviceId == Device))
        {
            db.DeviceCredentials.Add(new DeviceCredential { DeviceId = Device, SecretHash = "h", SessionVersion = "v1", CreatedAt = DateTime.UtcNow });
            db.SaveChanges();
        }
        return Build(db);
    }

    private UserStreakController Build(AppDbContext db) => new(db, _time)
    {
        ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("DeviceId", Device), new Claim("sv", "v1")], "test")),
            },
        },
    };

    private void At(string utc) => _time.SetUtcNow(DateTimeOffset.Parse(utc));

    private async Task<UserStreakDto> Read()
    {
        await using var db = NewDb();
        var result = await NewController(db).MarkReadToday(CancellationToken.None);
        return Assert.IsType<UserStreakDto>(Assert.IsType<OkObjectResult>(result).Value);
    }

    private async Task<UserStreakDto> Get()
    {
        await using var db = NewDb();
        var result = await NewController(db).Get(CancellationToken.None);
        return Assert.IsType<UserStreakDto>(Assert.IsType<OkObjectResult>(result.Result).Value);
    }

    private UserStreak Stored()
    {
        using var db = NewDb();
        return Assert.Single(db.UserStreaks.AsNoTracking().Where(s => s.DeviceId == Device));
    }

    [Fact]
    public async Task Prvni_GET_zalozi_profil_a_prvni_cteni_da_serii_1()
    {
        var dto = await Get();
        Assert.Equal(0, dto.CurrentStreak);
        Assert.Equal(1, dto.CurrentFreezes);

        dto = await Read();
        Assert.Equal(1, dto.CurrentStreak);
        Assert.Equal(new DateTime(2026, 12, 5, 0, 0, 0, DateTimeKind.Utc), dto.LastReadDay);
    }

    [Fact]
    public async Task Cteni_po_pulnoci_prazskeho_casu_patri_do_noveho_dne()
    {
        At("2026-12-05T20:00:00Z"); // 21:00 u nás
        await Read();
        At("2026-12-05T23:30:00Z"); // 0:30 6. 12. u nás, v UTC pořád 5. 12.
        var dto = await Read();
        Assert.Equal(2, dto.CurrentStreak);
        Assert.Equal(new DateTime(2026, 12, 6, 0, 0, 0, DateTimeKind.Utc), dto.LastReadDay);
    }

    [Fact]
    public async Task Vic_cteni_za_den_zvysi_serii_jen_jednou()
    {
        At("2026-12-05T06:00:00Z");
        await Read();
        At("2026-12-05T10:00:00Z");
        await Read();
        At("2026-12-05T22:59:00Z"); // 23:59 u nás
        var dto = await Read();
        Assert.Equal(1, dto.CurrentStreak);
    }

    [Fact]
    public async Task GET_kapky_neodecita_a_nic_neuklada()
    {
        At("2026-12-05T12:00:00Z");
        await Read();                       // série 1, kapka 1, poslední 5. 12.
        At("2026-12-07T12:00:00Z");         // 6. 12. nečetl
        var dto = await Get();
        Assert.Equal(1, dto.CurrentStreak);
        Assert.Equal(1, dto.CurrentFreezes);     // kapka se spotřebuje až při „Čtu“

        var stored = Stored();
        Assert.Equal(1, stored.CurrentFreezes); // uloženo beze změny
        Assert.Equal(new DateTime(2026, 12, 5, 0, 0, 0, DateTimeKind.Utc), stored.lastReadDay);
    }

    [Fact]
    public async Task Regrese_noc_a_cteni_nestrhnou_kapku_dvakrat()
    {
        At("2026-12-05T12:00:00Z");
        await Read();                                   // série 1, kapka 1
        At("2026-12-06T23:05:00Z");                     // noční běh po 6. 12. (nečetl) = 0:05 7. 12.
        await using (var db = NewDb())
        {
            var messages = await StreakFreezeBackgroundService.CollectMessagesAsync(
                db, StreakRules.LocalDay(_time.GetUtcNow()), CancellationToken.None);
            Assert.Equal("Kniha zachráněna 💧", messages[Device].Title);
        }
        At("2026-12-07T08:00:00Z");
        var dto = await Read();
        Assert.Equal(2, dto.CurrentStreak);             // dřív by spadla na 1
        Assert.Equal(0, dto.CurrentFreezes);
    }

    [Fact]
    public async Task Bez_kapek_serie_skonci_a_zacne_znovu()
    {
        At("2026-12-05T12:00:00Z");
        await Read();
        At("2026-12-08T12:00:00Z"); // 6. a 7. 12. nečetl, kapka jen jedna
        var before = await Get();
        Assert.Equal(0, before.CurrentStreak);   // série už nežije, kapka zůstává
        Assert.Equal(1, before.CurrentFreezes);
        var dto = await Read();
        Assert.Equal(1, dto.CurrentStreak);
        Assert.Equal(1, dto.CurrentFreezes);     // kapky nestačily, tak se nestrhly
    }

    [Fact]
    public async Task Noc_posle_upozorneni_jen_jednou_a_jen_tem_co_necetli()
    {
        await using (var db = NewDb())
        {
            db.UserStreaks.AddRange(
                new UserStreak { DeviceId = "cetl", CurrentStreak = 3, CurrentFreezes = 0, lastReadDay = StreakRules.ToStored(new DateOnly(2026, 12, 6)) },
                new UserStreak { DeviceId = "kapka", CurrentStreak = 3, CurrentFreezes = 2, lastReadDay = StreakRules.ToStored(new DateOnly(2026, 12, 5)) },
                new UserStreak { DeviceId = "konec", CurrentStreak = 3, CurrentFreezes = 0, lastReadDay = StreakRules.ToStored(new DateOnly(2026, 12, 5)) },
                new UserStreak { DeviceId = "davno", CurrentStreak = 3, CurrentFreezes = 0, lastReadDay = StreakRules.ToStored(new DateOnly(2026, 11, 1)) });
            await db.SaveChangesAsync();
        }

        await using var read = NewDb();
        var messages = await StreakFreezeBackgroundService.CollectMessagesAsync(read, new DateOnly(2026, 12, 7), CancellationToken.None);

        Assert.Equal(["kapka", "konec"], messages.Keys.Order().ToArray());
        Assert.Contains("zbyde 1 kapka", messages["kapka"].Body);
        Assert.Equal("Oheň vyhasl 🔥", messages["konec"].Title);
    }

    private async Task<List<ReadingDayDto>> History()
    {
        await using var db = NewDb();
        var result = await NewController(db).History(CancellationToken.None);
        return Assert.IsType<List<ReadingDayDto>>(result.Value);
    }

    [Fact]
    public async Task Historie_uklada_den_a_cas_cteni_a_dny_pokryte_kapkou()
    {
        At("2026-12-05T12:00:00Z");
        await Read();
        At("2026-12-07T12:00:00Z");         // 6. 12. nečetl, kapka ho pokryje
        await Read();
        At("2026-12-07T15:00:00Z");
        await Read();                       // druhé „Čtu“ ten den historii nezdvojí

        var h = await History();
        Assert.Equal(["2026-12-07", "2026-12-06", "2026-12-05"], h.Select(x => x.Day));
        Assert.False(h[0].Frozen);
        Assert.Equal(DateTime.Parse("2026-12-07T12:00:00Z").ToUniversalTime(), h[0].ReadAt?.ToUniversalTime());
        Assert.True(h[1].Frozen);
        Assert.Null(h[1].ReadAt);
    }

    [Fact]
    public async Task Import_historie_prida_jen_chybejici_dny_a_ignoruje_budoucnost()
    {
        At("2026-12-05T12:00:00Z");
        await Read();

        await using (var db = NewDb())
        {
            var dto = new ReadingDayImportDto(["2026-12-05", "2026-12-03", "2099-01-01", "nesmysl"], ["2026-12-04", "2026-12-03"]);
            Assert.IsType<OkObjectResult>(await NewController(db).ImportHistory(dto, CancellationToken.None));
        }
        await using (var db = NewDb())
        {
            var dto = new ReadingDayImportDto(["2026-12-03"], []);
            await NewController(db).ImportHistory(dto, CancellationToken.None);
        }

        var h = await History();
        Assert.Equal(["2026-12-05", "2026-12-04", "2026-12-03"], h.Select(x => x.Day));
        Assert.NotNull(h[0].ReadAt);                 // původní záznam s časem zůstal
        Assert.True(h[1].Frozen);
        Assert.False(h[2].Frozen);
    }
}
