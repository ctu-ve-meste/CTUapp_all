using System.Net.Http.Json;
using System.Text.Json; // Nutno přidat
using CtuApp.Models;

namespace CtuApp.Services;

public class BookApiService
{
    private readonly HttpClient _httpClient;
    private const string BaseUrl = "http://192.168.0.241:5000/api/books";

    private static readonly JsonSerializerOptions _jsonOptions = new()
    {
        PropertyNameCaseInsensitive = true // TOTO JE KLÍČOVÉ
    };

    public BookApiService()
    {
        _httpClient = new HttpClient();
        _httpClient.Timeout = TimeSpan.FromSeconds(10);
    }

    public async Task<List<Book>> SearchBooksAsync(string query)
    {
        try
        {
            var response = await _httpClient.GetAsync($"{BaseUrl}/search?query={Uri.EscapeDataString(query)}");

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
            // Volá endpoint GET /api/books/{id}
            var response = await _httpClient.GetAsync($"{BaseUrl}/{id}");

            if (response.IsSuccessStatusCode)
            {
                return await response.Content.ReadFromJsonAsync<Book>(_jsonOptions);
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Chyba při načítání detailu: {ex.Message}");
        }
        return null;
    }
    // Metoda pro získání nebo vytvoření unikátního ID zařízení v mobilu [cite: 2026-02-15]
    private string GetDeviceId()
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
        var url = $"{BaseUrl.Replace("books", "userbooks")}/add?deviceId={deviceId}&bookId={bookId}";
        var response = await _httpClient.PostAsync(url, null);
        return response.IsSuccessStatusCode;
    }

    public async Task<List<Book>> GetTbrListAsync()
    {
        var deviceId = GetDeviceId();
        var url = $"{BaseUrl.Replace("books", "userbooks")}/list?deviceId={deviceId}";
        return await _httpClient.GetFromJsonAsync<List<Book>>(url) ?? new();
    }
}