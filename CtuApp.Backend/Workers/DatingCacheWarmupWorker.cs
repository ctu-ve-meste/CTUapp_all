using CtuApp.Backend.Services;

namespace CtuApp.Backend.Workers;

/// <summary>
/// Naplní cache seznamky hned po startu (ne až při prvním requestu) a pak ji obnovuje každých 12 h.
/// Při chybě to zkusí znovu za 5 minut. Do naplnění endpoint vrací rychlý náhodný vzorek.
/// </summary>
public class DatingCacheWarmupWorker(IServiceProvider services, ILogger<DatingCacheWarmupWorker> logger) : BackgroundService
{
    private static readonly TimeSpan RefreshInterval = TimeSpan.FromHours(12);
    private static readonly TimeSpan RetryInterval = TimeSpan.FromMinutes(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Nechá doběhnout migrace a start aplikace.
        await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken);

        while (!stoppingToken.IsCancellationRequested)
        {
            TimeSpan next;
            try
            {
                using var scope = services.CreateScope();
                await scope.ServiceProvider.GetRequiredService<DatingCacheService>().RefreshCacheAsync(stoppingToken);
                next = RefreshInterval;
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Plnění cache pro seznamku selhalo, zkusím to znovu za {Minutes} min.", RetryInterval.TotalMinutes);
                next = RetryInterval;
            }

            await Task.Delay(next, stoppingToken);
        }
    }
}
