using CtuApp.Models;
using Microsoft.Maui.Storage;
using System.Diagnostics;
using System.Text.Json;

namespace CtuApp.Services
{
    public class BookApiService
    {
        private const string ApiKeySlotName = "google_books_api_key";

        // Toto je tvůj REÁLNÝ KLÍČ
        private const string MyActualApiKey = "AIzaSyDV3frxLF-HM7z2VPZvwRYUqclUeVcb2b4";

        // HttpClient musí být static, aby aplikace nepadala při více požadavcích
        private static readonly HttpClient _httpClient = new HttpClient();

        public async Task SaveApiKeyAsync(string key)
        {
            await SecureStorage.Default.SetAsync(ApiKeySlotName, key);
        }

        public async Task<string> GetApiKeyAsync()
        {
            // 1. Zkusíme to vytáhnout z paměti telefonu
            var key = await SecureStorage.Default.GetAsync(ApiKeySlotName);

            // 2. Pokud je paměť prázdná (první spuštění), uložíme tam ten klíč z konstanty
            if (string.IsNullOrEmpty(key))
            {
                await SecureStorage.Default.SetAsync(ApiKeySlotName, MyActualApiKey);
                return MyActualApiKey;
            }

            return key;
        }

        public async Task<List<BookItem>> SearchBooksAsync(string query)
        {
            var key = await GetApiKeyAsync();
            // Ošetření mezer a diakritiky v hledaném textu
            string encodedQuery = Uri.EscapeDataString(query);
            string url = $"https://www.googleapis.com/books/v1/volumes?q=intitle:{encodedQuery}&langRestrict=cs&printType=books&key={key}";

            try
            {
                var response = await _httpClient.GetAsync(url);
                if (response.IsSuccessStatusCode)
                {
                    string json = await response.Content.ReadAsStringAsync();
                    var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
                    // Zatím vracíme surový text (JSON)
                    var root = JsonSerializer.Deserialize<GoogleBooksRoot>(json, options);
                    return root?.Items ?? new List<BookItem>();
                }
                return new List<BookItem>();
            }
            catch(Exception ex)
            {
                Debug.WriteLine($"Kritická chyba: {ex.Message}");
                return new List<BookItem>(); // OPRAVA: Musíme vrátit něco i při chybě
            }
        }
    }
}