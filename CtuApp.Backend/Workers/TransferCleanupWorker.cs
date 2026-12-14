using CtuApp.Backend.Models;
using Microsoft.EntityFrameworkCore;

namespace CtuApp.Backend.Workers;

/// <summary>Každou minutu smaže vypršené přenosové kódy a záznamy o dokončených přenosech (i když nikdo nevolá Create).</summary>
public class TransferCleanupWorker(IServiceScopeFactory scopes, TimeProvider time, ILogger<TransferCleanupWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1));
        do
        {
            try { await CleanAsync(stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
            catch (Exception ex) { logger.LogError(ex, "Úklid přenosových kódů selhal."); }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    public async Task CleanAsync(CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var now = time.GetUtcNow().UtcDateTime;
        await db.TransferCodes.Where(c => c.ExpiresAt <= now).ExecuteDeleteAsync(ct);
        await db.TransferClaims.Where(c => c.ExpiresAt <= now).ExecuteDeleteAsync(ct);
    }
}
