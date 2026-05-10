namespace CtuApp.Backend.Services;

public class KosmasDownloadService(HttpClient httpClient, IConfiguration config, ILogger<KosmasDownloadService> logger)
{
    private readonly string _customerId = config["Kosmas:CustomerId"] ?? throw new InvalidOperationException("Chybí Kosmas ID!");

    public async Task<string?> DownloadFeedAsync(string targetDirectory)
    {
        string url = $"https://firma.kosmas.cz/export_download.asp?verze=1.2&typ=zip&kod={_customerId}";
        logger.LogInformation("Zahajuji stahování kompletní databáze Kosmas z {url}", url);

        if (!Directory.Exists(targetDirectory)) Directory.CreateDirectory(targetDirectory);
        string filePath = Path.Combine(targetDirectory, $"kosmas_{DateTime.Now:yyyyMMdd_HHmmss}.zip");

        try
        {
            using var response = await httpClient.GetAsync(url, HttpCompletionOption.ResponseHeadersRead);

            if (!response.IsSuccessStatusCode)
            {
                logger.LogError("Kosmas API vrátilo chybu: {status}", response.StatusCode);
                return null;
            }

            using var fileStream = new FileStream(filePath, FileMode.Create, FileAccess.Write, FileShare.None, 8192, true);
            using var downloadStream = await response.Content.ReadAsStreamAsync();

            await downloadStream.CopyToAsync(fileStream);
            logger.LogInformation("ZIP Kosmas bezpečně uložen na disk: {path}", filePath);

            return filePath;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Chyba při stahování Kosmas feedu.");
            return null;
        }
    }
}