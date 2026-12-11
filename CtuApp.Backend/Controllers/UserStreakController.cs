using CtuApp.Backend.Models;
using CtuApp.Backend.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace CtuApp.Backend.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class UserStreakController(AppDbContext db, TimeProvider time) : ControllerBase
{
    private string? GetDeviceId() => User.FindFirstValue("DeviceId");

    [HttpGet]
    public async Task<ActionResult<UserStreakDto>> Get(CancellationToken ct)
    {
        var deviceId = GetDeviceId();
        if (string.IsNullOrEmpty(deviceId))
            return Unauthorized();

        var today = StreakRules.LocalDay(time.GetUtcNow());
        var streak = await FindAsync(deviceId, tracking: false, ct);

        if (streak is null)
        {
            // Startovní profil vzniká při prvním GET (jako dřív) – pod zámkem, aby souběžné první
            // požadavky nevytvořily dva řádky pro jedno zařízení.
            await using var tx = await BeginLockedAsync(deviceId, ct);
            streak = await FindAsync(deviceId, tracking: false, ct);
            if (streak is null)
            {
                var start = StreakRules.NewUser(today);
                streak = new UserStreak
                {
                    DeviceId = deviceId,
                    CurrentStreak = start.Streak,
                    CurrentFreezes = start.Freezes,
                    lastReadDay = StreakRules.ToStored(start.LastReadDay),
                };
                db.UserStreaks.Add(streak);
                await db.SaveChangesAsync(ct);
            }
            await tx.CommitAsync(ct);
        }

        // Vrací se stav platný dnes (odečtené kapky za zmeškané dny), ale do DB se nic nezapisuje.
        var view = StreakRules.Project(ToState(streak), today);
        return Ok(new UserStreakDto(view.Streak, view.Freezes, streak.lastReadDay));
    }

    [HttpPost("read")]
    public async Task<IActionResult> MarkReadToday(CancellationToken ct)
    {
        var deviceId = GetDeviceId();
        if (string.IsNullOrEmpty(deviceId))
            return Unauthorized();

        var today = StreakRules.LocalDay(time.GetUtcNow());

        // Zámek na zařízení: dvojí klepnutí / opakovaný požadavek po timeoutu se zpracuje postupně.
        await using var tx = await BeginLockedAsync(deviceId, ct);
        var streak = await FindAsync(deviceId, tracking: true, ct);

        if (streak is null)
        {
            var start = StreakRules.NewUser(today);
            streak = new UserStreak
            {
                DeviceId = deviceId,
                CurrentStreak = start.Streak,
                CurrentFreezes = start.Freezes,
                lastReadDay = StreakRules.ToStored(start.LastReadDay),
            };
            db.UserStreaks.Add(streak);
        }

        var before = ToState(streak);
        var after = StreakRules.Read(before, today);
        if (after != before || db.Entry(streak).State == EntityState.Added)
        {
            streak.CurrentStreak = after.Streak;
            streak.CurrentFreezes = after.Freezes;
            streak.lastReadDay = StreakRules.ToStored(after.LastReadDay);

            // Historie dnů: dnešní čtení s časem + dny pokryté kapkou.
            if (after.LastReadDay != before.LastReadDay)
            {
                var frozen = StreakRules.FrozenDays(before, today);
                var days = frozen.Append(today).Select(StreakRules.ToStored).ToList();
                var existing = await db.ReadingDays
                    .Where(r => r.DeviceId == deviceId && days.Contains(r.Day))
                    .Select(r => r.Day)
                    .ToListAsync(ct);
                foreach (var d in frozen)
                {
                    if (!existing.Contains(StreakRules.ToStored(d)))
                        db.ReadingDays.Add(new ReadingDay { DeviceId = deviceId, Day = StreakRules.ToStored(d), Frozen = true });
                }
                if (!existing.Contains(StreakRules.ToStored(today)))
                    db.ReadingDays.Add(new ReadingDay { DeviceId = deviceId, Day = StreakRules.ToStored(today), ReadAt = time.GetUtcNow().UtcDateTime });
            }

            await db.SaveChangesAsync(ct);
        }
        await tx.CommitAsync(ct);

        return Ok(new UserStreakDto(streak.CurrentStreak, streak.CurrentFreezes, streak.lastReadDay));
    }

    /// <summary>Čtenářská historie zařízení (dny čtení s časem a dny pokryté kapkou), nejnovější první.</summary>
    [HttpGet("history")]
    public async Task<ActionResult<List<ReadingDayDto>>> History(CancellationToken ct)
    {
        var deviceId = GetDeviceId();
        if (string.IsNullOrEmpty(deviceId))
            return Unauthorized();

        var rows = await db.ReadingDays.AsNoTracking()
            .Where(r => r.DeviceId == deviceId)
            .OrderByDescending(r => r.Day)
            .ToListAsync(ct);
        return rows.Select(r => new ReadingDayDto(DateOnly.FromDateTime(r.Day).ToString("yyyy-MM-dd"), r.ReadAt, r.Frozen)).ToList();
    }

    /// <summary>
    /// Jednorázové doplnění historie z telefonu (dny, které appka znala před zavedením serverové historie).
    /// Nic nepřepisuje, jen přidá chybějící dny (bez času čtení). Budoucí a příliš staré dny se ignorují.
    /// </summary>
    [HttpPost("history/import")]
    public async Task<IActionResult> ImportHistory([FromBody] ReadingDayImportDto dto, CancellationToken ct)
    {
        var deviceId = GetDeviceId();
        if (string.IsNullOrEmpty(deviceId))
            return Unauthorized();

        var today = StreakRules.LocalDay(time.GetUtcNow());
        var oldest = today.AddDays(-3660);

        static IEnumerable<DateOnly> Parse(IEnumerable<string>? items, DateOnly oldest, DateOnly today)
        {
            foreach (var item in (items ?? []).Take(4000))
                if (DateOnly.TryParseExact(item, "yyyy-MM-dd", out var d) && d >= oldest && d <= today)
                    yield return d;
        }

        var read = Parse(dto.ReadDays, oldest, today).ToHashSet();
        var frozen = Parse(dto.FrozenDays, oldest, today).Where(d => !read.Contains(d)).ToHashSet();
        if (read.Count == 0 && frozen.Count == 0) return Ok(new { added = 0 });

        await using var tx = await BeginLockedAsync(deviceId, ct);
        var existing = (await db.ReadingDays.Where(r => r.DeviceId == deviceId).Select(r => r.Day).ToListAsync(ct)).ToHashSet();
        var added = 0;
        foreach (var d in read.Concat(frozen))
        {
            var stored = StreakRules.ToStored(d);
            if (!existing.Add(stored)) continue;
            db.ReadingDays.Add(new ReadingDay { DeviceId = deviceId, Day = stored, Frozen = !read.Contains(d) });
            added++;
        }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return Ok(new { added });
    }

    private static StreakState ToState(UserStreak s) =>
        new(s.CurrentStreak, s.CurrentFreezes, StreakRules.FromStored(s.lastReadDay));

    // Index na DeviceId není unikátní (případné staré duplicity) → vždy stejný, nejstarší řádek.
    private Task<UserStreak?> FindAsync(string deviceId, bool tracking, CancellationToken ct)
    {
        var q = db.UserStreaks.Where(s => s.DeviceId == deviceId).OrderBy(s => s.Id);
        return (tracking ? q : q.AsNoTracking()).FirstOrDefaultAsync(ct);
    }

    private async Task<Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction> BeginLockedAsync(string deviceId, CancellationToken ct)
    {
        var tx = await db.Database.BeginTransactionAsync(ct);
        if (db.Database.IsNpgsql())
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtext({"streak:" + deviceId}))", ct);
        return tx;
    }
}

public record ReadingDayDto(string Day, DateTime? ReadAt, bool Frozen);

public record ReadingDayImportDto(List<string>? ReadDays, List<string>? FrozenDays);

public record UserStreakDto(int CurrentStreak, int CurrentFreezes, DateTime LastReadDay);
