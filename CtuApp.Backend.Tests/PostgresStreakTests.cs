using System.Security.Claims;
using CtuApp.Backend.Controllers;
using CtuApp.Backend.Models;
using CtuApp.Backend.Services;
using CtuApp.Backend.Workers;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;

namespace CtuApp.Backend.Tests;

/// <summary>
/// Volitelný test proti skutečnému PostgreSQL (migrace, pg_advisory_xact_lock, timestamptz).
/// Spustí se jen s proměnnou CTU_TEST_PG = connection string na PRÁZDNOU testovací databázi
/// (např. "Host=127.0.0.1;Port=55432;Database=ctu_test;Username=postgres"). V CI se přeskočí.
/// </summary>
[Collection("postgres")]
public class PostgresStreakTests
{
    private static readonly string? Conn = Environment.GetEnvironmentVariable("CTU_TEST_PG");

    private static AppDbContext NewDb() => new(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(Conn).Options);

    [Fact]
    public async Task Streak_proti_PostgreSQL_volitelne()
    {
        if (string.IsNullOrEmpty(Conn)) return; // bez CTU_TEST_PG se nic nespouští

        await using (var db = NewDb())
        {
            await db.Database.EnsureDeletedAsync();
            await db.Database.MigrateAsync();
        }

        await using (var seed = NewDb())
        {
            seed.DeviceCredentials.Add(new DeviceCredential { DeviceId = "pg-device", SecretHash = "h", SessionVersion = "v1", CreatedAt = DateTime.UtcNow });
            await seed.SaveChangesAsync();
        }
        var time = new FakeTimeProvider(DateTimeOffset.Parse("2026-12-05T08:00:00Z"));
        UserStreakController Controller(AppDbContext db) => new(db, time)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("DeviceId", "pg-device"), new Claim("sv", "v1")], "test")),
                },
            },
        };

        // Souběžné první GET + dvojí „Čtu“ → jeden řádek, série 1
        await Task.WhenAll(Enumerable.Range(0, 5).Select(async _ =>
        {
            await using var db = NewDb();
            await Controller(db).Get(CancellationToken.None);
        }));
        await Task.WhenAll(Enumerable.Range(0, 5).Select(async _ =>
        {
            await using var db = NewDb();
            await Controller(db).MarkReadToday(CancellationToken.None);
        }));

        await using (var db = NewDb())
        {
            var row = Assert.Single(await db.UserStreaks.Where(s => s.DeviceId == "pg-device").ToListAsync());
            Assert.Equal(1, row.CurrentStreak);
            Assert.Equal(new DateTime(2026, 12, 5, 0, 0, 0, DateTimeKind.Utc), row.lastReadDay);
        }

        // 6. 12. nečetl → noc na 7. 12.: upozornění o kapce, nic se nezapíše
        await using (var db = NewDb())
        {
            var messages = await StreakFreezeBackgroundService.CollectMessagesAsync(db, new DateOnly(2026, 12, 7), CancellationToken.None);
            Assert.Equal("Kniha zachráněna 💧", messages["pg-device"].Title);
        }

        time.SetUtcNow(DateTimeOffset.Parse("2026-12-06T23:30:00Z")); // 0:30 7. 12. u nás
        await using (var db = NewDb())
        {
            var result = await Controller(db).MarkReadToday(CancellationToken.None);
            var dto = Assert.IsType<UserStreakDto>(Assert.IsType<OkObjectResult>(result).Value);
            Assert.Equal(2, dto.CurrentStreak);
            Assert.Equal(0, dto.CurrentFreezes);
            Assert.Equal(new DateTime(2026, 12, 7, 0, 0, 0, DateTimeKind.Utc), dto.LastReadDay);
        }
    }
}

/// <summary>Volitelně (CTU_TEST_PG): migrace s novými sloupci akcí a unikátní Slug proti skutečnému PostgreSQL.</summary>
[Collection("postgres")]
public class PostgresAkceTests
{
    private static readonly string? Conn = Environment.GetEnvironmentVariable("CTU_TEST_PG");

    [Fact]
    public async Task Migrace_akci_a_unikatni_slug_volitelne()
    {
        if (string.IsNullOrEmpty(Conn)) return;
        var opts = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(Conn).Options;
        await using var db = new AppDbContext(opts);
        await db.Database.EnsureDeletedAsync();
        await db.Database.MigrateAsync();

        db.Akce.Add(new Akce { Nazev = "Stará", Rocnik = "3", Identifikator = "3" });          // bez údajů z webu
        db.Akce.Add(new Akce { Nazev = "A", Slug = "a", Zdarma = true, ProDeti = true });
        await db.SaveChangesAsync();
        var stara = await db.Akce.AsNoTracking().SingleAsync(a => a.Nazev == "Stará");
        Assert.Null(stara.Zdarma);

        db.Akce.Add(new Akce { Nazev = "A2", Slug = "a" });
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }
}
