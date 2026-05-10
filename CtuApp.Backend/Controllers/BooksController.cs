using CtuApp.Backend.Attributes;
using CtuApp.Backend.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace CtuApp.Backend.Controllers;

[ApiController]
[Route("api/[controller]")]
[ApiKey] // <-- ZABEZPEČÍME CELÝ CONTROLLER (Vyhledávání, detaily atd.)
public class BooksController(AppDbContext db, IConfiguration config, ILogger<BooksController> logger) : ControllerBase
{
    private readonly string _apiKey = config["GoogleBooks:ApiKey"]
        ?? throw new InvalidOperationException("Chybí Google API klíč v konfiguraci!");

    [HttpGet("search")]
    public async Task<IActionResult> SearchBooks([FromQuery] string query)
    {
        // Odstraněno omezení na minimálně 3 znaky
        if (string.IsNullOrWhiteSpace(query))
            return Ok(new List<BookDto>());

        var queryLower = query.ToLower().Trim();

        // 1. Získáme knihy z DB
        var books = await db.Books
            .Include(b => b.BookAuthors).ThenInclude(ba => ba.Author)
            .Where(b => EF.Functions.ILike(b.Title, $"%{query}%")
                     || EF.Functions.ILike(b.Series, $"%{query}%")
                     || b.Ean == query)
            .Where(b => b.Ean != null && (b.Ean.StartsWith("978") || b.Ean.StartsWith("979")))
            .ToListAsync();

        if (!books.Any())
            return Ok(new List<BookDto>());

        // 2. Hromadně spočítáme TBR body POUZE pro nalezené knihy
        var bookIds = books.Select(b => b.Id).ToList();
        var tbrCounts = await db.user_books
            .Where(ub => bookIds.Contains(ub.BookId))
            .GroupBy(ub => ub.BookId)
            .Select(g => new { BookId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.BookId, x => x.Count);

        // 3. Výpočet skóre a mapování v paměti
        var cleanBooks = books
            .GroupBy(b => b.Title?.ToLower().Trim() ?? "")
            .Select(g => g.First())
            .OrderByDescending(b =>
            {
                int score = 0;
                var seriesLower = b.Series?.ToLower() ?? "";
                var titleLower = b.Title?.ToLower() ?? "";

                // Extrémní bonus pro přesnou shodu, aby "To" předběhlo všechny ostatní knihy
                if (titleLower == queryLower) score += 1000;

                if (seriesLower != "" && seriesLower.Contains(queryLower)) score += 80;
                if (titleLower.StartsWith(queryLower + " ") || titleLower.StartsWith(queryLower + ":")) score += 50;

                // POPULARITY BONUS
                int tbrCount = tbrCounts.GetValueOrDefault(b.Id, 0);
                score += (tbrCount * 10);

                if (b.Ean != null && b.Ean.StartsWith("97880")) score += 10;

                return score;
            })
            // Další pojistka: kratší názvy se řadí před delší
            .ThenBy(b => b.Title?.Length ?? 0)
            .Select(b => new BookDto
            {
                Id = b.Id,
                Ean = b.Ean,
                Title = b.Title,
                Description = b.Description,
                ImageUrl = b.ImageUrl,
                Publisher = b.Publisher,
                Series = b.Series,
                Authors = b.BookAuthors.Select(ba => new AuthorDto { Id = ba.Author.Id, Name = ba.Author.Name }).ToList()
            })
            .Take(30)
            .ToList();

        return Ok(cleanBooks);
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> GetBookDetail(int id)
    {
        var book = await db.Books
            .Include(b => b.BookAuthors)
            .ThenInclude(ba => ba.Author)
            .Where(b => b.Id == id)
            .Select(b => new BookDto
            {
                Id = b.Id,
                Ean = b.Ean,
                Title = b.Title,
                Description = b.Description,
                ImageUrl = b.ImageUrl,
                Publisher = b.Publisher,
                // Oříznutí cyklických vazeb
                Authors = b.BookAuthors.Select(ba => new AuthorDto
                {
                    Id = ba.Author.Id,
                    Name = ba.Author.Name
                }).ToList()
            })
            .FirstOrDefaultAsync();

        if (book == null) return NotFound();
        return Ok(book);
    }

    // --- ZDE JE TA ZMĚNA ---
    [AllowAnonymous] // <-- ODEMKNE JEN TENTO ENDPOINT PRO GLIDE (OBRÁZKY)
    [HttpGet("cover/{ean}")]
    public async Task<IActionResult> GetCover(string ean)
    {

        var cachePath = Path.Combine("wwwroot", "covers", $"{ean}.jpg");
        //Cache
        if (System.IO.File.Exists(cachePath))
        {
            System.IO.File.SetLastAccessTimeUtc(cachePath, DateTime.UtcNow);

            Response.Headers.Append("X-Image-Source", "Local-Cache");
            return File(await System.IO.File.ReadAllBytesAsync(cachePath), "image/jpeg");
        }

        using var client = new HttpClient();
        client.Timeout = TimeSpan.FromSeconds(5);
        client.DefaultRequestHeaders.Add("Referer", "https://www.ctuvemeste.cz/");
        client.DefaultRequestHeaders.Add("User-Agent", "CtuApp-Bot/1.0");
        //DB
        var dbBook = await db.Books.FirstOrDefaultAsync(b => b.Ean == ean);
        if (dbBook != null && !string.IsNullOrEmpty(dbBook.ImageUrl))
        {
            try
            {
                var response = await client.GetAsync(dbBook.ImageUrl);
                if (response.IsSuccessStatusCode)
                {
                    Response.Headers.Append("X-Image-Source", "Database-Url");
                    return await SaveAndReturnImage(response, cachePath);
                }
            }
            catch { /* Pokud odkaz v DB nefunguje, pokračujeme k fallbackům */ }
        }

        // OpenLibrary Fallback
        var olResponse = await client.GetAsync($"https://covers.openlibrary.org/b/isbn/{ean}-L.jpg?default=404");
        if (olResponse.IsSuccessStatusCode && (olResponse.Content.Headers.ContentLength ?? 0) > 500)
        {
            Response.Headers.Append("X-Image-Source", "OpenLibrary");
            return await SaveAndReturnImage(olResponse, cachePath);
        }

        // ObalkyKnih Fallback
        var okResponse = await client.GetAsync($"https://cache.obalkyknih.cz/api/cover?isbn={ean}");
        if (okResponse.IsSuccessStatusCode && (okResponse.Content.Headers.ContentLength ?? 0) > 1000)
        {
            Response.Headers.Append("X-Image-Source", "ObalkyKnih");
            return await SaveAndReturnImage(okResponse, cachePath);
        }

        // Google Books Fallback
        var googleUrl = $"https://www.googleapis.com/books/v1/volumes?q=isbn:{ean}&key={_apiKey}";
        var gResponse = await client.GetAsync(googleUrl);
        if (gResponse.IsSuccessStatusCode)
        {
            var json = await gResponse.Content.ReadFromJsonAsync<JsonElement>();
            if (json.TryGetProperty("items", out var items) && items.GetArrayLength() > 0)
            {
                var volumeInfo = items[0].GetProperty("volumeInfo");
                if (volumeInfo.TryGetProperty("imageLinks", out var links) && links.TryGetProperty("thumbnail", out var thumb))
                {
                    var imgUrl = thumb.GetString()?.Replace("http://", "https://");
                    if (!string.IsNullOrEmpty(imgUrl))
                    {
                        var imgResponse = await client.GetAsync(imgUrl);
                        Response.Headers.Append("X-Image-Source", "GoogleBooks");
                        return await SaveAndReturnImage(imgResponse, cachePath);
                    }
                }
            }
        }

        Response.Headers.Append("X-Image-Source", "None-Found-In-Chain");
        return NotFound();
    }

    private async Task<IActionResult> SaveAndReturnImage(HttpResponseMessage response, string path)
    {
        var content = await response.Content.ReadAsByteArrayAsync();
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await System.IO.File.WriteAllBytesAsync(path, content);
        return File(content, "image/jpeg");
    }
}