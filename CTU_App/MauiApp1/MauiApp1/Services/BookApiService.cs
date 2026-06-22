using CtuApp.Models;
using System.Net.Http.Json;
using System.Text.Json;
using System.Net.Http.Headers;

namespace CtuApp.Services;

public class BookApiService
{
    private readonly HttpClient _httpClient;
#if DEBUG
    // Lokální adresa pro testování ve Visual Studiu (Debug režim)
    private const string BaseUrl = "http://192.168.0.57:5000/api";
#else
    private const string BaseUrl = "https://cvm.vzdyonline.cz/api";
#endif

    private static readonly JsonSerializerOptions _jsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public BookApiService()
    {
        _httpClient = new HttpClient();
        _httpClient.Timeout = TimeSpan.FromSeconds(10);
    }
    public async Task EnsureAuthenticatedAsync()
    {
        var token = Preferences.Get("DeviceJwtToken", string.Empty);

        if (string.IsNullOrEmpty(token))
        {
            var deviceId = GetDeviceId();
            var response = await _httpClient.PostAsJsonAsync($"{BaseUrl}/auth/register", new { DeviceId = deviceId });

            if (response.IsSuccessStatusCode)
            {
                var result = await response.Content.ReadFromJsonAsync<TokenResponse>(_jsonOptions);
                token = result?.Token;
                if (!string.IsNullOrEmpty(token))
                {
                    Preferences.Set("DeviceJwtToken", token);
                }
            }
        }

        if (!string.IsNullOrEmpty(token))
        {
            _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }
    }
    public async Task<bool> DeleteDeviceDataAsync()
    {
        try
        {
            var token = Preferences.Get("DeviceJwtToken", string.Empty);
            if (string.IsNullOrEmpty(token)) return false;

            // Vytáhneš ID zařízení, které už v mobilu dávno máš
            var deviceId = GetDeviceId();

            _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            // Pošleš požadavek na správný endpoint i s ID
            var response = await _httpClient.DeleteAsync($"{BaseUrl}/Security/delete-data/{deviceId}");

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
        try
        {
            // Ujistíme se, že máme platný JWT token v hlavičce HttpClientu
            await EnsureAuthenticatedAsync();

            var url = $"{BaseUrl}/device/register";

            // Backend očekává token jako čistý string v těle (FromBody), 
            // proto ho serializujeme přímo jako prostý text/json
            var response = await _httpClient.PostAsJsonAsync(url, pushToken);

            return response.IsSuccessStatusCode;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Chyba při registraci push tokenu: {ex.Message}");
            return false;
        }
    }
    public class TokenResponse { public string? Token { get; set; } }
    public async Task<List<Book>> GetDatingBooksAsync()
    {
        try
        {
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

        return new List<Book>();
    }
    public async Task<bool> ReportMissingBookAsync(string title)
    {
        try
        {
            await EnsureAuthenticatedAsync();
            var url = $"{BaseUrl}/books/report";

            // Posíláme anonymní objekt, který odpovídá struktuře ReportBookDto na backendu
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
            var url = $"{BaseUrl}/userbooks/{bookId}/status";
            var response = await _httpClient.PutAsJsonAsync(url, new { StatusIndex = statusIndex });

            if (!response.IsSuccessStatusCode)
            {
                var error = await response.Content.ReadAsStringAsync();
                System.Diagnostics.Debug.WriteLine($"Server vrátil chybu: {response.StatusCode} - {error}");
            }

            return response.IsSuccessStatusCode;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Kritická chyba při updatu statusu: {ex.Message}");
            return false;
        }
    }
    public async Task<List<Book>> SearchBooksAsync(string query)
    {
        try
        {
            var response = await _httpClient.GetAsync($"{BaseUrl}/books/search?query={Uri.EscapeDataString(query)}");
            if (response.IsSuccessStatusCode)
            {
                return await response.Content.ReadFromJsonAsync<List<Book>>(_jsonOptions) ?? new List<Book>();
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Chyba při hledání: {ex.Message}");
        }
        return new List<Book>();
    }
    public async Task<Book?> GetBookDetailAsync(int id)
    {
        try
        {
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
        return null;
    }
    // Metoda pro získání nebo vytvoření unikátního ID zařízení v mobilu [cite: 2026-02-15]
    public string GetDeviceId()
    {
        var id = Preferences.Get("AnonymousUserId", string.Empty);
        if (string.IsNullOrEmpty(id))
        {
            id = Guid.NewGuid().ToString();
            Preferences.Set("AnonymousUserId", id);
        }
        return id;
    }

    public async Task<bool> AddToTbrAsync(int bookId)
    {
        // ODSTRANĚNO: deviceId z URL
        var url = $"{BaseUrl}/userbooks/add?bookId={bookId}";
        var response = await _httpClient.PostAsync(url, null);
        return response.IsSuccessStatusCode;
    }

    public async Task<List<Book>> GetTbrListAsync()
    {
        try
        {
            // ODSTRANĚNO: deviceId z URL
            var url = $"{BaseUrl}/userbooks/list";
            return await _httpClient.GetFromJsonAsync<List<Book>>(url, _jsonOptions) ?? new List<Book>();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Chyba při stahování TBR listu: {ex.Message}");
            return new List<Book>();
        }
    }
    public async Task<bool> IsInTbrAsync(int bookId)
    {
        try
        {
            // ODSTRANĚNO: deviceId z URL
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
}