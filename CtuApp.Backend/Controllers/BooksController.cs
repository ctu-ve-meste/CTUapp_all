using CtuApp.Backend.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace CtuApp.Backend.Controllers;

[ApiController]
[Route("api/[controller]")]
public class BooksController(AppDbContext db) : ControllerBase
{
    // Tvůj integrovaný klíč
    private readonly string _apiKey = "AIzaSyDV3frxLF-HM7z2VPZvwRYUqclUeVcb2b4";

    [HttpGet("search")]
    public async Task<IActionResult> SearchBooks([FromQuery] string query)
    {
        if (string.IsNullOrWhiteSpace(query) || query.Length < 3)
            return Ok(new List<Book>());

        // 1. Nejprve získáme surová data z DB
        var rawBooks = await db.Books
            .Include(b => b.Authors)
            .Where(b => EF.Functions.ILike(b.Title, $"%{query}%") || b.Ean == query)
            .ToListAsync();

        // 2. FILTROVÁNÍ DUPLICIT: Seskupíme podle názvu a autorů, abychom neměli 9 Krysařů
        var books = rawBooks
            .GroupBy(b => new {
                Title = b.Title.Trim().ToLower(),
                Authors = string.Join("|", b.Authors.OrderBy(a => a.Name).Select(a => a.Name))
            })
            .Select(g => g.First())
            .Take(20)
            .ToList();

        using var client = new HttpClient();
        bool changed = false;
        if (changed) await db.SaveChangesAsync();

        return Ok(books);
    }
    [HttpGet("{id}")]
    public async Task<IActionResult> GetBookDetail(int id)
    {
        var book = await db.Books.Include(b => b.Authors).FirstOrDefaultAsync(b => b.Id == id);
        if (book == null) return NotFound();

        // Pokud popis chybí, dotáhneme ho teď (pouze pro tuhle jednu knihu)
        if (string.IsNullOrEmpty(book.Description) && !string.IsNullOrEmpty(book.Ean))
        {
            using var client = new HttpClient();
            var googleUrl = $"https://www.googleapis.com/books/v1/volumes?q=isbn:{book.Ean}&key={_apiKey}";
            var response = await client.GetAsync(googleUrl);

            if (response.IsSuccessStatusCode)
            {
                var json = await response.Content.ReadFromJsonAsync<JsonElement>();
                if (json.TryGetProperty("items", out var items) && items.GetArrayLength() > 0)
                {
                    var volumeInfo = items[0].GetProperty("volumeInfo");
                    if (volumeInfo.TryGetProperty("description", out var desc))
                    {
                        book.Description = desc.GetString();
                        await db.SaveChangesAsync();
                    }
                }
            }
        }

        return Ok(book);
    }
    [HttpGet("cover/{ean}")]
    public async Task<IActionResult> GetCover(string ean)
    {
        var cachePath = Path.Combine("wwwroot", "covers", $"{ean}.jpg");

        if (System.IO.File.Exists(cachePath))
        {
            Response.Headers.Append("X-Image-Source", "Local-Cache");
            return File(await System.IO.File.ReadAllBytesAsync(cachePath), "image/jpeg");
        }

        using var client = new HttpClient();
        client.Timeout = TimeSpan.FromSeconds(5);
        client.DefaultRequestHeaders.Add("Referer", "https://www.ctuvemeste.cz/");
        client.DefaultRequestHeaders.Add("User-Agent", "CtuApp-Bot/1.0");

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