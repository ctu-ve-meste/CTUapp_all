using System.Xml;

namespace CtuApp.Backend.Services;

public class NkpDownloadService(HttpClient httpClient, ILogger<NkpDownloadService> logger)
{
    private const string BaseUrl = "https://aleph.nkp.cz/OAI";
    private const string SetSpec = "NKC";
    private const string MetadataPrefix = "marc21";

    // Denní import stahuje jen nedávné změny (ne celou národní bibliografii). Přesah 2 dnů
    // je bezpečnostní rezerva pro případ, že by noční běh jeden den vynechal.
    private const int LookbackDays = 2;

    // Pojistka proti nekonečné smyčce, kdyby OAI server vracel resumptionToken stále dokola.
    private const int MaxPages = 1000;

    // aleph.nkp.cz umí občas zahodit spojení (RST/timeout) uprostřed velké stránky.
    private const int MaxDownloadAttempts = 3;
    private static readonly TimeSpan RetryBaseDelay = TimeSpan.FromSeconds(3);

    public async Task<string?> DownloadFeedAsync(string targetDirectory, DateTime? fromDate = null)
    {
        string from = (fromDate ?? DateTime.UtcNow.AddDays(-LookbackDays)).ToString("yyyy-MM-dd");
        logger.LogInformation("Zahajuji stahování NKP feedu (OAI-PMH, MARC21) od data {from}...", from);

        if (!Directory.Exists(targetDirectory)) Directory.CreateDirectory(targetDirectory);
        string pagesDirectory = Path.Combine(targetDirectory, $"nkp_{DateTime.Now:yyyyMMdd_HHmmss}");
        Directory.CreateDirectory(pagesDirectory);

        string? nextUrl = $"{BaseUrl}?verb=ListRecords&metadataPrefix={MetadataPrefix}&set={SetSpec}&from={from}";
        int page = 0;
        int successfulPages = 0;

        while (!string.IsNullOrEmpty(nextUrl) && page < MaxPages)
        {
            page++;
            string pageFilePath = Path.Combine(pagesDirectory, $"page_{page:D5}.xml");

            try
            {
                await DownloadFileSafelyAsync(nextUrl, pageFilePath);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Chyba při stahování stránky {page} z NKP. Zpracuji alespoň již stažené stránky.", page);
                if (File.Exists(pageFilePath))
                {
                    try { File.Delete(pageFilePath); } catch { /* úklid je best-effort, nekritické */ }
                }
                break;
            }

            successfulPages++;

            string? token;
            try
            {
                token = await ExtractResumptionTokenAsync(pageFilePath);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Nepodařilo se přečíst resumptionToken ze stránky {page}, považuji ji za poslední.", page);
                token = null;
            }

            nextUrl = string.IsNullOrEmpty(token) ? null : $"{BaseUrl}?verb=ListRecords&resumptionToken={Uri.EscapeDataString(token)}";

            logger.LogInformation("NKP: Stažena stránka {page}.", page);
        }

        if (page >= MaxPages)
        {
            logger.LogWarning("NKP: Dosažen bezpečnostní limit {max} stránek, stahování ukončeno předčasně.", MaxPages);
        }

        if (successfulPages == 0)
        {
            logger.LogError("NKP: Nepodařilo se stáhnout ani jednu stránku dat.");
            return null;
        }

        logger.LogInformation("NKP: Stahování dokončeno, celkem {count} stránek uloženo do {dir}.", successfulPages, pagesDirectory);
        return pagesDirectory;
    }

    private async Task DownloadFileSafelyAsync(string url, string destinationPath)
    {
        for (int attempt = 1; attempt <= MaxDownloadAttempts; attempt++)
        {
            try
            {
                using var response = await httpClient.GetAsync(url, HttpCompletionOption.ResponseHeadersRead);
                response.EnsureSuccessStatusCode();

                using var fileStream = new FileStream(destinationPath, FileMode.Create, FileAccess.Write, FileShare.None, 8192, true);
                using var downloadStream = await response.Content.ReadAsStreamAsync();

                await downloadStream.CopyToAsync(fileStream);
                return;
            }
            catch (Exception ex) when (attempt < MaxDownloadAttempts && (ex is HttpRequestException || ex is TaskCanceledException || ex is IOException))
            {
                logger.LogWarning(ex, "NKP: pokus {attempt}/{max} o stažení {url} selhal, zkouším znovu za {delay}s.",
                    attempt, MaxDownloadAttempts, url, RetryBaseDelay.TotalSeconds * attempt);
                await Task.Delay(RetryBaseDelay * attempt);
            }
        }
    }

    private async Task<string?> ExtractResumptionTokenAsync(string xmlFilePath)
    {
        using var stream = File.OpenRead(xmlFilePath);
        var settings = new XmlReaderSettings { Async = true, IgnoreWhitespace = true };
        using var reader = XmlReader.Create(stream, settings);

        while (await reader.ReadAsync())
        {
            if (reader.NodeType == XmlNodeType.Element && reader.LocalName == "resumptionToken")
            {
                string token = await reader.ReadElementContentAsStringAsync();
                return string.IsNullOrWhiteSpace(token) ? null : token.Trim();
            }
        }

        return null;
    }
}
