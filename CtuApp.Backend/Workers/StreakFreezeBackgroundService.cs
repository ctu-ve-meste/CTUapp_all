using CtuApp.Backend.Models;
﻿using CtuApp.Backend.Services;
using Microsoft.EntityFrameworkCore;

namespace CtuApp.Backend.Workers;

/// <summary>
/// Po půlnoci pražského času (0:05) upozorní uživatele, kteří včera nečetli: kapka pokryla den, nebo série skončila.
/// Do DB nezapisuje – kapky se odečítají „líně“ podle <see cref="StreakRules"/> při GET/„Čtu“.
/// (Dřív worker kapku strhl, ale neposunul den posledního čtení, a další „Čtu“ ji strhlo podruhé.)
/// </summary>
public class StreakFreezeBackgroundService(
    IServiceScopeFactory scopeFactory,
    TimeProvider time,
    ILogger<StreakFreezeBackgroundService> logger) : BackgroundService
{
    // Kandidáti: série mohla být naživu nejvýš tolik dní bez čtení, kolik měl kapek – víc než rok neřešíme.
    private const int MaxLookbackDays = 400;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (StreakRules.UsingBuiltInZone)
            logger.LogWarning("Systém nemá tzdata pro Europe/Prague – používá se vestavěné pravidlo SEČ/SELČ.");

        while (!stoppingToken.IsCancellationRequested)
        {
            var now = time.GetUtcNow();
            var delay = StreakRules.NextNightlyRunUtc(now) - now;
            logger.LogInformation("StreakFreezeBackgroundService: next run in {Delay}", delay);

            try
            {
                await Task.Delay(delay, time, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }

            try
            {
                await ProcessAsync(stoppingToken);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "StreakFreezeBackgroundService: run failed");
            }
        }
    }

    internal async Task ProcessAsync(CancellationToken ct)
    {
        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var notificationService = scope.ServiceProvider.GetRequiredService<NotificationService>();

        var today = StreakRules.LocalDay(time.GetUtcNow());
        var messages = await CollectMessagesAsync(db, today, ct);

        if (messages.Count == 0)
        {
            logger.LogInformation("StreakFreezeBackgroundService: no at-risk users today");
            return;
        }

        logger.LogInformation("StreakFreezeBackgroundService: notifying {Count} users", messages.Count);

        // Tokeny jedním dotazem (dřív jeden dotaz na uživatele).
        var deviceIds = messages.Keys.ToList();
        var tokens = await db.DeviceTokens
            .AsNoTracking()
            .Where(t => deviceIds.Contains(t.DeviceId))
            .Select(t => new { t.Id, t.DeviceId, t.Token })
            .ToListAsync(ct);

        foreach (var group in tokens.GroupBy(t => t.DeviceId))
        {
            var (title, body) = messages[group.Key];
            try
            {
                // Jen nejnovější token zařízení: staré tokeny (po přeinstalaci, z dřívější appky) by
                // jinak poslaly stejnou notifikaci víckrát.
                var newest = group.OrderByDescending(t => t.Id).First().Token;
                var invalid = await notificationService.SendNotificationAsync([newest], title, body);
                if (invalid.Count > 0)
                {
                    await db.DeviceTokens.Where(t => invalid.Contains(t.Token)).ExecuteDeleteAsync(ct);
                }
            }
            catch (Exception ex)
            {
                // Bez DeviceId v logu (GDPR) – stačí vědět, že push selhal.
                logger.LogError(ex, "StreakFreezeBackgroundService: push failed");
            }
        }
    }

    /// <summary>Komu a co poslat po noci, která uzavřela den <c>today - 1</c>. Nic nezapisuje.</summary>
    internal static async Task<Dictionary<string, (string Title, string Body)>> CollectMessagesAsync(
        AppDbContext db, DateOnly today, CancellationToken ct)
    {
        var yesterday = StreakRules.ToStored(today.AddDays(-1));
        var oldest = StreakRules.ToStored(today.AddDays(-MaxLookbackDays));

        var candidates = await db.UserStreaks
            .AsNoTracking()
            .Where(s => s.CurrentStreak > 0 && s.lastReadDay < yesterday && s.lastReadDay >= oldest)
            .OrderBy(s => s.Id)
            .Select(s => new { s.DeviceId, s.CurrentStreak, s.CurrentFreezes, s.lastReadDay })
            .ToListAsync(ct);

        var messages = new Dictionary<string, (string Title, string Body)>();
        foreach (var c in candidates)
        {
            if (messages.ContainsKey(c.DeviceId)) continue; // případná duplicita řádků – stačí jedno upozornění
            var state = new StreakState(c.CurrentStreak, c.CurrentFreezes, StreakRules.FromStored(c.lastReadDay));
            var outcome = StreakRules.Nightly(state, today, out var after);
            if (outcome == NightlyOutcome.None) continue;
            messages[c.DeviceId] = Message(outcome, after.Freezes);
        }

        return messages;
    }

    internal static (string Title, string Body) Message(NightlyOutcome outcome, int freezesLeft) => outcome switch
    {
        // Kapka se strhne až při „Čtu“ (StreakRules.Read), proto text říká, že kapka sérii zachrání, ne že se už použila.
        NightlyOutcome.FreezeUsed => ("Kniha zachráněna 💧", freezesLeft == 0
            ? "Včerejšek ti pokryje kapka vody, série zůstává. Je to ale tvoje poslední kapka, dnes si přečti aspoň kousek."
            : $"Včerejšek ti pokryje kapka vody, série zůstává. Po dnešním čtení ti zbyde {freezesLeft} {FreezeWord(freezesLeft)}."),
        _ => ("Oheň vyhasl 🔥", "Kapky vody na zmeškané dny nestačily. Tvůj streak skončil, ale kapky ti zůstaly a můžeš začít znovu."),
    };

    private static string FreezeWord(int count) => count switch
    {
        1 => "kapka",
        2 or 3 or 4 => "kapky",
        _ => "kapek"
    };
}
