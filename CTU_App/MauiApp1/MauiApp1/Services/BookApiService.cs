using CtuApp.Models;
using System.Net.Http.Json;
using System.Text.Json; // Nutno přidat

namespace CtuApp.Services;

public class BookApiService
{
    private readonly HttpClient _httpClient;
    private const string BaseUrl = "http://192.168.0.241:5000/api";

    private static readonly JsonSerializerOptions _jsonOptions = new()
    {
        PropertyNameCaseInsensitive = true // TOTO JE KLÍČOVÉ
    };

    public BookApiService()
    {
        _httpClient = new HttpClient();
        _httpClient.Timeout = TimeSpan.FromSeconds(10);
        _httpClient.DefaultRequestHeaders.Add("X-Api-Key", Secrets.ApiKey);
    }
    public async Task<bool> UpdateStatusAsync(int bookId, int statusIndex)
    {
        try
        {
            // Musíme backendu říct, KDO ten status mění
            var deviceId = GetDeviceId();

            var url = $"{BaseUrl}/userbooks/{bookId}/status?deviceId={deviceId}";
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
                // Přidáváme _jsonOptions jako druhý parametr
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
            var url = $"{BaseUrl}/books/{id}";
            var response = await _httpClient.GetAsync(url);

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
        var deviceId = GetDeviceId();
        // Upravíme URL tak, aby směřovala na userbooks místo books [cite: 2026-02-15]
        var url = $"{BaseUrl}/userbooks/add?deviceId={deviceId}&bookId={bookId}";
        var response = await _httpClient.PostAsync(url, null);
        return response.IsSuccessStatusCode;
    }

    public async Task<List<Book>> GetTbrListAsync()
    {
        try
        {
            var deviceId = GetDeviceId();
            // BaseUrl už obsahuje /api, takže takto je to správně
            var url = $"{BaseUrl}/UserBooks/list?deviceId={deviceId}";

            // Přidán _jsonOptions pro správné parsování velkých/malých písmen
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
            var deviceId = GetDeviceId();
            // PŘIDEJ LOMÍTKO před userbooks!
            var url = $"{BaseUrl}/userbooks/check?deviceId={deviceId}&bookId={bookId}";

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