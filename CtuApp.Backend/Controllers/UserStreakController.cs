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
            await db.SaveChangesAsync(ct);
        }
        await tx.CommitAsync(ct);

        return Ok(new UserStreakDto(streak.CurrentStreak, streak.CurrentFreezes, streak.lastReadDay));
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

public record UserStreakDto(int CurrentStreak, int CurrentFreezes, DateTime LastReadDay);
