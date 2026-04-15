namespace CtuApp.Backend.Workers;

public class CoverCleanupWorker(ILogger<CoverCleanupWorker> logger) : BackgroundService
{
    private readonly string _cacheDir = Path.Combine("wwwroot", "covers");

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            logger.LogInformation("Spouštím čištění starých obálek...");

            try
            {
                if (Directory.Exists(_cacheDir))
                {
                    var files = Directory.GetFiles(_cacheDir);
                    var limit = DateTime.Now.AddDays(-30);

                    foreach (var file in files)
                    {
                        var lastAccess = File.GetLastAccessTime(file);
                        if (lastAccess < limit)
                        {
                            File.Delete(file);
                            logger.LogInformation($"Smazána stará obálka: {Path.GetFileName(file)}");
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Chyba při čištění obálek.");
            }

            // Počkej 24 hodin do další kontroly
            await Task.Delay(TimeSpan.FromDays(1), stoppingToken);
        }
    }
}