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
}