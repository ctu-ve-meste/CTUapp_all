using CtuApp.Backend.Models;
using CtuApp.Backend.Services;
using Microsoft.EntityFrameworkCore;

namespace CtuApp.Backend.Workers;


public class StreakFreezeBackgroundService(
    IServiceScopeFactory scopeFactory,
    ILogger<StreakFreezeBackgroundService> logger) : BackgroundService
{
    private static readonly TimeSpan RunTimeUtc = new(23, 05, 00);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            var delay = GetDelayUntilNextRun();
            logger.LogInformation("StreakFreezeBackgroundService: next run in {Delay}", delay);

            try
            {
                await Task.Delay(delay, stoppingToken);
            }
            catch (TaskCanceledException)
            {
                break;
            }

            try
            {
                await ProcessStreakFreezesAsync(stoppingToken);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "StreakFreezeBackgroundService: run failed");
            }
        }
    }

    private static TimeSpan GetDelayUntilNextRun()
    {
        var now = DateTime.UtcNow;
        var todayRun = now.Date + RunTimeUtc;
        var nextRun = todayRun > now ? todayRun : todayRun.AddDays(1);
        return nextRun - now;
    }

    private async Task ProcessStreakFreezesAsync(CancellationToken ct)
    {
        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var notificationService = scope.ServiceProvider.GetRequiredService<NotificationService>();

        var today = DateTime.UtcNow.Date;
        var yesterday = today.AddDays(-1);

        // Změna: Bereme všechny, co včera nečetli (i ty bez mrazíků)
        var atRiskUsers = await db.UserStreaks
            .Where(s => s.lastReadDay.Date == yesterday && s.CurrentFreezes >= 0 && s.CurrentStreak > 0)
            .ToListAsync(ct);

        if (atRiskUsers.Count == 0)
        {
            logger.LogInformation("StreakFreezeBackgroundService: no at-risk users today");
            return;
        }

        logger.LogInformation("StreakFreezeBackgroundService: processing {Count} at-risk users", atRiskUsers.Count);

        // Slovník pro zachování původního stavu mrazíků před odečtením (kvůli textu notifikace)
        var oldFreezesState = new Dictionary<string, int>();

        foreach (var streak in atRiskUsers)
        {
            oldFreezesState[streak.DeviceId] = streak.CurrentFreezes;

            if (streak.CurrentFreezes > 0)
            {
                streak.CurrentFreezes -= 1;
            }
            else
            {
                streak.CurrentStreak = 0;
            }
        }

        await db.SaveChangesAsync(ct);

        foreach (var streak in atRiskUsers)
        {
            var tokens = await db.DeviceTokens
                .Where(t => t.DeviceId == streak.DeviceId)
                .Select(t => t.Token)
                .ToListAsync(ct);

            if (tokens.Count == 0) continue;

            int oldFreezes = oldFreezesState[streak.DeviceId];
            string title = oldFreezes > 0 ? "Kniha zachráněna 💧" : "Oheň vyhasl 🔥";
            string message = oldFreezes > 0
                ? (streak.CurrentFreezes == 0
                    ? "Ještě že máš kapku vody! Oheň je uhašen. To byla ale poslední kapka — zítra už musíš číst."
                    : $"Ještě že máš kapku vody! Oheň je uhašen. Zbývá ti ještě {streak.CurrentFreezes} {FreezeWord(streak.CurrentFreezes)}.")
                : "Neměl jsi žádné kapky vody a včera jsi nečetl. Tvůj streak nadobro skončil.";

            try
            {
                await notificationService.SendNotificationAsync(tokens, title, message);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "StreakFreezeBackgroundService: push failed for DeviceId {DeviceId}", streak.DeviceId);
            }
        }
    }

    private static string FreezeWord(int count) => count switch
    {
        1 => "kapka",
        2 or 3 or 4 => "kapky",
        _ => "kapek"
    };
}