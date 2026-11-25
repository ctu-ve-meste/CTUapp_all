using CtuApp.Models;
using System.Net.Http.Json;
using System.Text.Json;
using System.Net.Http.Headers;
using Sentry;

namespace CtuApp.Services;

public class BookApiService
{
    private readonly HttpClient _httpClient;
    private const string BaseUrl = CtuApp.MauiProgram.ApiBaseUrl;
    private readonly SemaphoreSlim _authLock = new(1, 1);
    private readonly SemaphoreSlim _pushTokenLock = new(1, 1);

    private static readonly JsonSerializerOptions _jsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly DataCache _cache;

    public BookApiService(HttpClient httpClient, DataCache cache)
    {
        _httpClient = httpClient;
        _cache = cache;
    }
    public async Task EnsureAuthenticatedAsync()
    {
        // 1. ZÁMEK: Nikdy neregistrovat uživatele, pokud ještě nesouhlasil s podmínkami
        if (!Preferences.Get("AgreedToLegal", false))
        {
            return;
        }

        // 2. Fast path
        var token = await SecureStorage.Default.GetAsync("DeviceJwtToken");
        if (!string.IsNullOrEmpty(token) && !IsTokenExpiredOrExpiringSoon(token))
        {
            _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
            return;
        }

        // 3. Zámek pro souběžná volání
        await _authLock.WaitAsync();
        try
        {
            // Zbytek vaší původní logiky...
            token = await SecureStorage.Default.GetAsync("DeviceJwtToken");

            // Token (nyní s krátkou expirací na backendu) je potřeba tiše obnovit dřív, než vyprší -
            // /auth/register s uloženým DeviceSecret funguje i pro existující zařízení jako refresh.
            if (string.IsNullOrEmpty(token) || IsTokenExpiredOrExpiringSoon(token))
            {
                var deviceId = await GetDeviceIdAsync();
                var deviceSecret = await SecureStorage.Default.GetAsync("DeviceSecret");
                var response = await _httpClient.PostAsJsonAsync($"{BaseUrl}/auth/register", new { DeviceId = deviceId, DeviceSecret = deviceSecret });

                if (response.IsSuccessStatusCode)
                {
                    var result = await response.Content.ReadFromJsonAsync<TokenResponse>(_jsonOptions);
                    token = result?.Token;

                    if (!string.IsNullOrEmpty(token))
                    {
                        await SecureStorage.Default.SetAsync("DeviceJwtToken", token);
                    }

                    if (!string.IsNullOrEmpty(result?.DeviceSecret))
                    {
                        await SecureStorage.Default.SetAsync("DeviceSecret", result.DeviceSecret);
                    }
                }
            }
        }
        finally
        {
            _authLock.Release();
        }

        if (!string.IsNullOrEmpty(token))
        {
            _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }
    }

    // Dekóduje JWT payload lokálně (bez ověření podpisu - to dělá server) jen pro zjištění expirace,
    // aby appka obnovila token dřív, než jí server začne vracet 401.
    private static bool IsTokenExpiredOrExpiringSoon(string jwt)
    {
        try
        {
            var parts = jwt.Split('.');
            if (parts.Length < 2) return true;

            var payload = parts[1].Replace('-', '+').Replace('_', '/');
            switch (payload.Length % 4)
            {
                case 2: payload += "=="; break;
                case 3: payload += "="; break;
            }

            var json = JsonDocument.Parse(Convert.FromBase64String(payload));
            if (!json.RootElement.TryGetProperty("exp", out var expElement))
                return true;

            var expiresAt = DateTimeOffset.FromUnixTimeSeconds(expElement.GetInt64());
            return DateTimeOffset.UtcNow >= expiresAt - TimeSpan.FromDays(1);
        }
        catch
        {
            return true;
        }
    }

    /// <summary>
    /// Stáhne streak ze serveru a uloží ho do Preferences. Při chybě nebo zrušení (ct, např. krátký timeout
    /// z Deníku) vrací false a lokální data nechá beze změny.
    /// </summary>
    public async Task<bool> PullUserStreakAsync(CancellationToken ct = default)
    {
        var transaction = SentrySdk.StartTransaction("BookApiService.PullUserStreakAsync", "http.client");
        SentrySdk.ConfigureScope(scope => scope.Transaction = transaction);
        try
        {
            // Přihlášení se při zrušení jen přestane čekat a doběhne na pozadí: přerušená registrace
            // by mohla ztratit DeviceSecret vrácený serverem.
            await EnsureAuthenticatedAsync().WaitAsync(ct);

            var response = await _httpClient.GetAsync($"{BaseUrl}/userstreak", ct);
            if (!response.IsSuccessStatusCode)
            {
                System.Diagnostics.Debug.WriteLine($"[STREAK PULL CHYBA]: {response.StatusCode}");
                return false;
            }

            var dto = await response.Content.ReadFromJsonAsync<UserStreakDto>(_jsonOptions, ct);
            if (dto is null) return false;

            Preferences.Set("StreakFreezes", dto.CurrentFreezes);
            Preferences.Set("dayStreak", dto.CurrentStreak);
            Preferences.Set("lastReadingDay", dto.LastReadDay.ToLocalTime());

            return true;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[STREAK PULL VÝJIMKA]: {ex.Message}");
            return false;
        }
        finally
        {
            transaction.Finish();
        }
    }

    public async Task<UserStreakDto?> MarkReadTodayAsync()
    {
        var transaction = SentrySdk.StartTransaction("BookApiService.MarkReadTodayAsync", "http.client");
        SentrySdk.ConfigureScope(scope => scope.Transaction = transaction);
        try
        {
            await EnsureAuthenticatedAsync();

            var response = await _httpClient.PostAsync($"{BaseUrl}/userstreak/read", null);

            if (response.IsSuccessStatusCode)
            {
                var dto = await response.Content.ReadFromJsonAsync<UserStreakDto>(_jsonOptions);
                if (dto != null)
                {
                    Preferences.Set("StreakFreezes", dto.CurrentFreezes);
                    Preferences.Set("dayStreak", dto.CurrentStreak);
                    Preferences.Set("lastReadingDay", dto.LastReadDay.ToLocalTime());
                }
                return dto;
            }
            else
            {
                System.Diagnostics.Debug.WriteLine($"[MARK READ CHYBA]: {response.StatusCode}");
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[MARK READ VÝJIMKA]: {ex.Message}");
        }
        finally
        {
            transaction.Finish();
        }

        return null;
    }

    public async Task<bool> DeleteDeviceDataAsync()
    {
        try
        {
            var token = await SecureStorage.Default.GetAsync("DeviceJwtToken");
            if (string.IsNullOrEmpty(token)) return false;

            var deviceId = await GetDeviceIdAsync();
            _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            var response = await _httpClient.DeleteAsync($"{BaseUrl}/Security/delete-data");

            if (!response.IsSuccessStatusCode)
            {
                var errorContent = await response.Content.ReadAsStringAsync();
                System.Diagnostics.Debug.WriteLine($"[DELETE CHYBA]: Kód {response.StatusCode} - {errorContent}");
                return false;
            }

            return true;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[DELETE VÝJIMKA]: {ex.Message}");
            return false;
        }
    }
    public async Task<bool> RegisterPushTokenAsync(string pushToken)
    {
        // Ochrana před Firebase TokenChanged eventem během Consent Page
        if (!Preferences.Get("AgreedToLegal", false))
        {
            return false;
        }

        await _pushTokenLock.WaitAsync();
        try
        {
            var lastRegistered = Preferences.Get("LastRegisteredFcmToken", string.Empty);
            if (!string.IsNullOrEmpty(lastRegistered) && lastRegistered == pushToken)
            {
                return true;
            }

            await EnsureAuthenticatedAsync();
            var url = $"{BaseUrl}/device/register";
            var response = await _httpClient.PostAsJsonAsync(url, pushToken);

            if (response.IsSuccessStatusCode)
            {
                Preferences.Set("LastRegisteredFcmToken", pushToken);
            }
            else
            {
                System.Diagnostics.Debug.WriteLine($"[DEVICE REGISTER CHYBA]: {response.StatusCode}");
            }

            return response.IsSuccessStatusCode;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Chyba při registraci push tokenu: {ex.Message}");
            return false;
        }
        finally
        {
            _pushTokenLock.Release();
        }
    }
    public class TokenResponse { public string? Token { get; set; } public string? DeviceSecret { get; set; } }
    public async Task<List<Book>> GetDatingBooksAsync()
    {
        var transaction = SentrySdk.StartTransaction("BookApiService.GetDatingBooksAsync", "http.client");
        SentrySdk.ConfigureScope(scope => scope.Transaction = transaction);
        try
        {
            await EnsureAuthenticatedAsync();
            var request = new HttpRequestMessage(HttpMethod.Get, $"{BaseUrl}/books/dating");
            var response = await _httpClient.SendAsync(request);

            if (response.IsSuccessStatusCode)
            {
                var content = await response.Content.ReadAsStringAsync();
                return JsonSerializer.Deserialize<List<Book>>(content, _jsonOptions) ?? new List<Book>();
            }
            else
            {
                System.Diagnostics.Debug.WriteLine($"[DATING API CHYBA]: Kód {response.StatusCode} - {response.ReasonPhrase}");
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[DATING API VÝJIMKA]: {ex.Message}");
        }
        finally
        {
            transaction.Finish();
        }

        return new List<Book>();
    }
    public async Task<bool> ReportMissingBookAsync(string title)
    {
        try
        {
            await EnsureAuthenticatedAsync();
            var url = $"{BaseUrl}/books/report";
            var response = await _httpClient.PostAsJsonAsync(url, new { Title = title });
            return response.IsSuccessStatusCode;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Chyba při hlášení knihy: {ex.Message}");
            return false;
        }
    }
    public async Task<bool> UpdateStatusAsync(int bookId, int statusIndex)
    {
        try
        {
            await EnsureAuthenticatedAsync();
            var url = $"{BaseUrl}/userbooks/{bookId}/status";
            var response = await _httpClient.PutAsJsonAsync(url, new { StatusIndex = statusIndex });

            if (!response.IsSuccessStatusCode)
            {
                var error = await response.Content.ReadAsStringAsync();
                System.Diagnostics.Debug.WriteLine($"Server vrátil chybu: {response.StatusCode} - {error}");
            }
            else
            {
                _cache.Invalidate(DataCache.ShelfKey);
            }

            return response.IsSuccessStatusCode;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Kritická chyba při updatu statusu: {ex.Message}");
            return false;
        }
    }
    public async Task<List<Book>?> SearchBooksAsync(string query, CancellationToken ct = default)
    {
        var transaction = SentrySdk.StartTransaction("BookApiService.SearchBooksAsync", "http.client");
        SentrySdk.ConfigureScope(scope => scope.Transaction = transaction);
        try
        {
            await EnsureAuthenticatedAsync();
            var response = await _httpClient.GetAsync($"{BaseUrl}/books/search?query={Uri.EscapeDataString(query)}", ct);
            if (response.IsSuccessStatusCode)
            {
                return await response.Content.ReadFromJsonAsync<List<Book>>(_jsonOptions, cancellationToken: ct) ?? new List<Book>();
            }
            else
            {
                System.Diagnostics.Debug.WriteLine($"[API ERROR] Search vrátil status: {response.StatusCode}");
                return null;
            }
        }
        catch (TaskCanceledException)
        {
            throw; // Záměrné přerušení z UI
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Chyba při hledání: {ex.Message}");
            return null;
        }
        finally
        {
            transaction.Finish();
        }
    }
    public async Task<Book?> GetBookDetailAsync(int id)
    {
        var transaction = SentrySdk.StartTransaction("BookApiService.GetBookDetailAsync", "http.client");
        SentrySdk.ConfigureScope(scope => scope.Transaction = transaction);
        try
        {
            await EnsureAuthenticatedAsync();
            var response = await _httpClient.GetAsync($"{BaseUrl}/books/{id}");
            if (response.IsSuccessStatusCode)
            {
                return await response.Content.ReadFromJsonAsync<Book>(_jsonOptions);
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Chyba při detailu: {ex.Message}");
        }
        finally
        {
            transaction.Finish();
        }
        return null;
    }
    public async Task<string> GetDeviceIdAsync()
    {
        var id = await SecureStorage.Default.GetAsync("AnonymousUserId");
        if (string.IsNullOrEmpty(id))
        {
            id = Guid.NewGuid().ToString();
            await SecureStorage.Default.SetAsync("AnonymousUserId", id);
        }

        SentrySdk.ConfigureScope(scope =>
        {
            scope.User = new Sentry.SentryUser { Id = HashId(id) };
        });

        return id;
    }

    private static string HashId(string value)
    {
        var bytes = System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(value));
        return Convert.ToHexString(bytes);
    }

    public async Task<bool> AddToTbrAsync(int bookId)
    {
        try
        {
            await EnsureAuthenticatedAsync();
            var url = $"{BaseUrl}/userbooks/add?bookId={bookId}";
            var response = await _httpClient.PostAsync(url, null);
            if (response.IsSuccessStatusCode)
                _cache.Invalidate(DataCache.ShelfKey);
            return response.IsSuccessStatusCode;
        }
        catch (Exception ex)
        {
            // Dřív výjimka (např. bez sítě) probublala až do async void obsluhy a shodila aplikaci
            System.Diagnostics.Debug.WriteLine($"Chyba při přidávání do poličky: {ex.Message}");
            return false;
        }
    }

    /// <summary>Polička ze serveru; při chybě <c>null</c> (aby se chyba nezaměnila s prázdnou poličkou).</summary>
    public async Task<List<Book>?> GetTbrListAsync()
    {
        var transaction = SentrySdk.StartTransaction("BookApiService.GetTbrListAsync", "http.client");
        SentrySdk.ConfigureScope(scope => scope.Transaction = transaction);
        try
        {
            await EnsureAuthenticatedAsync();
            var url = $"{BaseUrl}/userbooks/list";
            return await _httpClient.GetFromJsonAsync<List<Book>>(url, _jsonOptions) ?? new List<Book>();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Chyba při stahování TBR listu: {ex.Message}");
            return null;
        }
        finally
        {
            transaction.Finish();
        }
    }
    public async Task<bool> RemoveFromTbrAsync(int bookId)
    {
        try
        {
            await EnsureAuthenticatedAsync();
            var response = await _httpClient.DeleteAsync($"{BaseUrl}/userbooks/{bookId}");
            if (response.IsSuccessStatusCode)
                _cache.Invalidate(DataCache.ShelfKey);
            return response.IsSuccessStatusCode;
        }
        catch { return false; }
    }
    public async Task<bool> IsInTbrAsync(int bookId)
    {
        try
        {
            await EnsureAuthenticatedAsync();
            var url = $"{BaseUrl}/userbooks/check?bookId={bookId}";
            var response = await _httpClient.GetAsync(url);

            if (response.IsSuccessStatusCode)
            {
                return await response.Content.ReadFromJsonAsync<bool>(_jsonOptions);
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Chyba při kontrole TBR: {ex.Message}");
        }
        return false;
    }

    public async Task<List<Filter>> getFiltersFromDB()
    {
        try
        {
            // [Route("api/[controller]")] + [HttpGet] => GET api/filter (název akce v URL není)
            var url = $"{BaseUrl}/filter";
            return await _httpClient.GetFromJsonAsync<List<Filter>>(url, _jsonOptions) ?? new List<Filter>();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Chyba při stahování filtrů: {ex.Message}");
            return new List<Filter>();
        }
    }
}
public record UserStreakDto(int CurrentStreak, int CurrentFreezes, DateTime LastReadDay);