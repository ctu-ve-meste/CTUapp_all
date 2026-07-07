using CtuApp.Backend.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace CtuApp.Backend.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class UserStreakController(AppDbContext db) : ControllerBase
{
    private string? GetDeviceId() => User.FindFirstValue("DeviceId");

    [HttpGet]
    public async Task<ActionResult<UserStreakDto>> Get(CancellationToken ct)
    {
        var deviceId = GetDeviceId();
        if (string.IsNullOrEmpty(deviceId))
            return Unauthorized();

        var streak = await db.UserStreaks
            .FirstOrDefaultAsync(s => s.DeviceId == deviceId, ct);

        // Pokud uživatel ještě v databázi není, vytvoříme mu startovní profil
        if (streak is null)
        {
            streak = new UserStreak
            {
                DeviceId = deviceId,
                CurrentStreak = 0,
                CurrentFreezes = 1,
                lastReadDay = DateTime.UtcNow.Date.AddDays(-1)
            };
            db.UserStreaks.Add(streak);
            await db.SaveChangesAsync(ct);
        }

        return Ok(new UserStreakDto(streak.CurrentStreak, streak.CurrentFreezes, streak.lastReadDay));
    }

    [HttpPost("read")]
    public async Task<IActionResult> MarkReadToday(CancellationToken ct)
    {
        var deviceId = GetDeviceId();
        if (string.IsNullOrEmpty(deviceId))
            return Unauthorized();

        var streak = await db.UserStreaks
            .FirstOrDefaultAsync(s => s.DeviceId == deviceId, ct);

        // Fail-safe pro jistotu, i když by ho měl vytvořit už Get
        if (streak is null)
        {
            streak = new UserStreak
            {
                DeviceId = deviceId,
                CurrentStreak = 0,
                CurrentFreezes = 1,
                lastReadDay = DateTime.UtcNow.Date.AddDays(-1)
            };
            db.UserStreaks.Add(streak);
        }

        // Porovnáváme pouze datum bez času, abychom zamezili bugům
        var today = DateTime.UtcNow.Date;
        var lastRead = streak.lastReadDay.Date;

        if (today == lastRead)
        {
            // Už dnes četl, nic nezvyšujeme, jen vrátíme aktuální stav
            return Ok(new UserStreakDto(streak.CurrentStreak, streak.CurrentFreezes, streak.lastReadDay));
        }

        // Výpočet zameškaných dnů
        var missedDays = (today - lastRead).Days - 1;

        if (missedDays == 0)
        {
            // Četl včera, streak plynule roste
            streak.CurrentStreak++;
        }
        else if (missedDays > 0 && streak.CurrentFreezes >= missedDays)
        {
            // Vynechal dny, ale zachrání ho mrazíky
            streak.CurrentFreezes -= missedDays;
            streak.CurrentStreak++;
        }
        else
        {
            // Nečetl a neměl dost mrazíků -> streak padá na 1 (protože dnes četl)
            streak.CurrentStreak = 1;
        }

        streak.lastReadDay = today;

        // Tvoje herní mechanika: Každých 50 dní aktivního streaku přidá 1 mrazík
        if (streak.CurrentStreak > 0 && streak.CurrentStreak % 50 == 0)
        {
            streak.CurrentFreezes++;
        }

        await db.SaveChangesAsync(ct);

        // Vracíme klientovi nový zdroj pravdy
        return Ok(new UserStreakDto(streak.CurrentStreak, streak.CurrentFreezes, streak.lastReadDay));
    }
}

public record UserStreakDto(int CurrentStreak, int CurrentFreezes, DateTime LastReadDay);