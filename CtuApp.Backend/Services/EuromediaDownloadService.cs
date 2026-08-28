using CtuApp.Backend.Models;
using System.Text.Json;

namespace CtuApp.Backend.Services;

public class EuromediaDownloadService(HttpClient httpClient, IConfiguration config, ILogger<EuromediaDownloadService> logger)
{
    private readonly string _login = config["Euromedia:Login"] ?? throw new InvalidOperationException("Chybí Euromedia login!");
    private readonly string _password = config["Euromedia:Password"] ?? throw new InvalidOperationException("Chybí Euromedia heslo!");

    public async Task<string?> DownloadFeedAsync(string syncType, string targetDirectory)
    {
        string tokenUrl = $"b2bGate/v2?login={_login}&password={_password}&synctype={syncType}";
        //string tokenUrl = $"https://test-vo.knizniweb.cz/b2bGate/v2?login={_login}&password={_password}&synctype={syncType}"; // testovací URL pro token
        logger.LogInformation("Zahajuji komunikaci s Euromedií pro typ: {syncType}", syncType);

        // --- FÁZE 1: BEZPEČNÉ ZÍSKÁNÍ TOKENU ---
        using var tokenResponseHttp = await httpClient.GetAsync(tokenUrl);
        string tokenRawContent = await tokenResponseHttp.Content.ReadAsStringAsync();

        if (string.IsNullOrWhiteSpace(tokenRawContent))
        {
            logger.LogError("Euromedia vrátila prázdné tělo při žádosti o token. HTTP Status: {status}", tokenResponseHttp.StatusCode);
            return null;
        }

        EuromediaTokenResponse? tokenResponse;
        try
        {
            tokenResponse = JsonSerializer.Deserialize<EuromediaTokenResponse>(tokenRawContent);
        }
        catch (JsonException)
        {
            logger.LogError("Euromedia nevrátila platný JSON. HTTP {status}. Surová odpověď: {body}", tokenResponseHttp.StatusCode, tokenRawContent);
            return null;
        }

        if (tokenResponse == null || string.IsNullOrEmpty(tokenResponse.Token))
        {
            logger.LogError("Nepodařilo se získat token z Euromedie. Zpráva od distributora: {msg}", tokenResponse?.Message);
            return null;
        }

        string token = tokenResponse.Token;
        logger.LogInformation("Získán token: {token} (Status: {status}). Čekám na vygenerování feedu...", token, tokenResponse.Status);

        // --- FÁZE 2: BEZPEČNÝ POLLING (KONTROLA STATUSU) ---
        string statusUrl = $"b2bGate/v2?login={_login}&password={_password}&token={token}";
        //string statusUrl = $"https://test-vo.knizniweb.cz/b2bGate/v2?login={_login}&password={_password}&token={token}"; testovací URL pro status
        EuromediaStatusResponse? statusResponse = null;

        int maxAttempts = 120; // Max 1 hodinu čekání (120 * 30 sekund)
        for (int i = 0; i < maxAttempts; i++)
        {
            await Task.Delay(30000);

            using var statusResponseHttp = await httpClient.GetAsync(statusUrl);
            string statusRawContent = await statusResponseHttp.Content.ReadAsStringAsync();

            // 1. Zpracování podle HTTP kódů (jak káže dokumentace)
            if (statusResponseHttp.StatusCode == System.Net.HttpStatusCode.Forbidden) // 403
            {
                logger.LogError("Euromedia 403: Překročen limit nebo špatné heslo. Vzdávám to.");
                return null; // Zde máš pravdu, nemá smysl pokračovat
            }
            if (statusResponseHttp.StatusCode == System.Net.HttpStatusCode.BadRequest || // 400
                statusResponseHttp.StatusCode == System.Net.HttpStatusCode.Gone)         // 410
            {
                logger.LogError("Euromedia {status}: Kritická chyba ({body}). Vzdávám to.", statusResponseHttp.StatusCode, statusRawContent);
                return null;
            }
            if (statusResponseHttp.StatusCode == System.Net.HttpStatusCode.InternalServerError || // 500
                statusResponseHttp.StatusCode == System.Net.HttpStatusCode.ServiceUnavailable)    // 503
            {
                logger.LogWarning("Euromedia má výpadek serveru ({status}). Zkusím to znovu v dalším cyklu.", statusResponseHttp.StatusCode);
                continue; // Pouze tady má smysl počkat a zkusit to znovu
            }

            // 2. Teprve teď, když víme, že je to 200 nebo 204, parsujeme JSON
            try
            {
                statusResponse = JsonSerializer.Deserialize<EuromediaStatusResponse>(statusRawContent);
            }
            catch (JsonException)
            {
                logger.LogError("Očekával se JSON, ale přišel nesmysl: {body}", statusRawContent);
                return null;
            }
            if (statusResponse?.Status == 200 && !string.IsNullOrEmpty(statusResponse.Url))
            {
                logger.LogInformation("Feed úspěšně připraven. Stahuji z URL: {url}", statusResponse.Url);
                break; // Ukončí čekání a jde stahovat ZIP
            }

            if (statusResponse?.Status == 204)
            {
                logger.LogInformation("Euromedia generuje data (pokus {i}/{max})...", i + 1, maxAttempts);
            }
            else
            {
                logger.LogError("Chyba při generování uvnitř Euromedie: Status {status} - {msg}", statusResponse?.Status, statusResponse?.Message);
                return null;
            }
        }

        if (statusResponse?.Status != 200 || string.IsNullOrEmpty(statusResponse.Url))
        {
            logger.LogError("Vypršel limit. Euromedia nestihla vygenerovat soubor včas.");
            return null;
        }

        // --- FÁZE 3: MEMORY-SAFE STAŽENÍ ZIPU ---
        if (!Directory.Exists(targetDirectory)) Directory.CreateDirectory(targetDirectory);
        string filePath = Path.Combine(targetDirectory, $"euromedia_{syncType}_{DateTime.Now:yyyyMMdd_HHmmss}.zip");

        await DownloadFileSafelyAsync(statusResponse.Url, filePath);
        return filePath;
    }

    private async Task DownloadFileSafelyAsync(string fileUrl, string destinationPath)
    {
        using var response = await httpClient.GetAsync(fileUrl, HttpCompletionOption.ResponseHeadersRead);
        response.EnsureSuccessStatusCode();

        using var fileStream = new FileStream(destinationPath, FileMode.Create, FileAccess.Write, FileShare.None, 8192, true);
        using var downloadStream = await response.Content.ReadAsStreamAsync();

        await downloadStream.CopyToAsync(fileStream);
        logger.LogInformation("ZIP bezpečně uložen na disk: {path}", destinationPath);
    }
}