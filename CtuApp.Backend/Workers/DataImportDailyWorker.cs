using CtuApp.Backend.Models;
using CtuApp.Backend.Services;
using Microsoft.EntityFrameworkCore;

namespace CtuApp.Backend.Workers;

public class DataImportDailyWorker(IServiceProvider services, ILogger<DataImportDailyWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("Denní plánovač pro importy spuštěn.");

        while (!stoppingToken.IsCancellationRequested)
        {
            var now = DateTime.Now;
            var targetTime = new DateTime(now.Year, now.Month, now.Day, 1, 0, 0);
            //var targetTime = DateTime.Now.AddSeconds(30); // Pro testování, spustí se za 30 sekund

            if (now > targetTime)
            {
                targetTime = targetTime.AddDays(1);
            }

            var delay = targetTime - now;
            logger.LogInformation("Další automatický import proběhne za {hours}h {minutes}m (v {time}).", delay.Hours, delay.Minutes, targetTime);

            await Task.Delay(delay, stoppingToken);

            if (!stoppingToken.IsCancellationRequested)
            {
                await RunImportPipelineAsync();
            }
        }
    }

    private async Task RunImportPipelineAsync()
    {
        logger.LogInformation("Zahajuji noční import pipeline...");

        using var scope = services.CreateScope();
        string tempDir = Path.Combine(Directory.GetCurrentDirectory(), "temp_import");
        if (!Directory.Exists(tempDir)) Directory.CreateDirectory(tempDir);

        // --- EUROMEDIA ---
        try
        {
            var euromediaDownloader = scope.ServiceProvider.GetRequiredService<EuromediaDownloadService>();
            var euromediaParser = scope.ServiceProvider.GetRequiredService<EuromediaParserService>();

            logger.LogInformation("Worker: Stahuji Euromedia číselníky...");
            var ciselnikyZip = await euromediaDownloader.DownloadFeedAsync("C", tempDir);
            if (ciselnikyZip != null)
            {
                await euromediaParser.ProcessCiselnikyZipAsync(ciselnikyZip);
                System.IO.File.Delete(ciselnikyZip);
            }

            logger.LogInformation("Worker: Stahuji Euromedia tituly...");
            var titulyZip = await euromediaDownloader.DownloadFeedAsync("T", tempDir);
            if (titulyZip != null)
            {
                await euromediaParser.ProcessTitulyZipAsync(titulyZip);
                System.IO.File.Delete(titulyZip);
            }

            logger.LogInformation("Worker: Import Euromedie úspěšně dokončen.");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Kritická chyba při importu Euromedie. Pipeline pokračuje dál.");
        }

        // --- KOSMAS ---
        try
        {
            logger.LogInformation("Worker: Zahajuji import z Kosmasu...");
            var kosmasDownloader = scope.ServiceProvider.GetRequiredService<KosmasDownloadService>();
            var kosmasParser = scope.ServiceProvider.GetRequiredService<KosmasParserService>();

            var kosmasZip = await kosmasDownloader.DownloadFeedAsync(tempDir);
            if (kosmasZip != null)
            {
                await kosmasParser.ProcessZipAsync(kosmasZip);
                System.IO.File.Delete(kosmasZip);
            }

            logger.LogInformation("Worker: Import Kosmasu úspěšně dokončen.");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Kritická chyba při importu Kosmasu.");
        }

        // --- NKP ---
        // TODO: [TOS BLOKER] Hromadný denní harvest MARC21 záznamů z aleph.nkp.cz (celý SetSpec "NKC")
        // přesahuje rámec technicky otevřeného OAI-PMH rozhraní. NK ČR u opakovaného/komerčního
        // strojového stahování bibliografických dat obvykle vyžaduje smluvní ujednání o přebírání dat.
        // Kontaktovat: Národní knihovna ČR, oddělení souborů národních autorit / referátu bibliografie
        // (kontakty na https://www.nkp.cz), s popisem: denní inkrementální harvest setu NKC přes
        // OAI-PMH pro potřeby mobilní appky "Čtu ve městě", a vyžádat si potvrzení, že je to v souladu
        // s podmínkami užití, případně podmínky smlouvy. Import je do vyjasnění vypnutý.
        /*
        try
        {
            logger.LogInformation("Worker: Zahajuji import z NKP (OAI-PMH/MARC21)...");
            var nkpDownloader = scope.ServiceProvider.GetRequiredService<NkpDownloadService>();
            var nkpParser = scope.ServiceProvider.GetRequiredService<NkpParserService>();

            var nkpPagesDirectory = await nkpDownloader.DownloadFeedAsync(tempDir);
            if (nkpPagesDirectory != null)
            {
                await nkpParser.ProcessDirectoryAsync(nkpPagesDirectory);
                System.IO.Directory.Delete(nkpPagesDirectory, recursive: true);
            }

            logger.LogInformation("Worker: Import NKP úspěšně dokončen.");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Kritická chyba při importu NKP. Pipeline pokračuje dál.");
        }
        */

        // --- FÁZE 4: AUTOMATICKÝ ÚKLID DATABÁZE (GARBAGE COLLECTION) ---
        try
        {
            logger.LogInformation("Worker: Spouštím noční úklid databáze (mazání autorů bez knih)...");

            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            // Smaže autory, kteří nemají žádný záznam v propojovací tabulce BookAuthors
            await dbContext.Database.ExecuteSqlRawAsync(@"
                DELETE FROM authors 
                WHERE NOT EXISTS (
                    SELECT 1 FROM ""BookAuthors"" 
                    WHERE ""BookAuthors"".""AuthorId"" = authors.""Id""
                );
            ");

            logger.LogInformation("Worker: Úklid databáze dokončen.");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Chyba při nočním úklidu databáze.");
        }

        logger.LogInformation("Worker: Celá importní pipeline byla dokončena. Volám DatingCacheService.cs");

        // --- FÁZE 5: PŘEDGENEROVÁNÍ CACHE PRO SEZNAMKU ---
        try
        {
            var datingCache = scope.ServiceProvider.GetRequiredService<DatingCacheService>();
            await datingCache.RefreshCacheAsync();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Chyba při přípravě cache pro seznamku.");
        }

    }
}
