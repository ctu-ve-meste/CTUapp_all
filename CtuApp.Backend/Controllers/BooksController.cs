using CtuApp.Backend.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Net;
using System.Net.Sockets;
using System.Security.Claims;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace CtuApp.Backend.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class BooksController(AppDbContext db, IConfiguration config, ILogger<BooksController> logger, IHttpClientFactory httpClientFactory) : ControllerBase
{
    private readonly string _apiKey = config["GoogleBooks:ApiKey"]
        ?? throw new InvalidOperationException("Chybí Google API klíč v konfiguraci!");

    [HttpGet("search")]
    public async Task<IActionResult> SearchBooks([FromQuery] string query)
    {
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

                if (titleLower == queryLower) score += 1000;
                if (seriesLower != "" && seriesLower.Contains(queryLower)) score += 80;
                if (titleLower.StartsWith(queryLower + " ") || titleLower.StartsWith(queryLower + ":")) score += 50;

                int tbrCount = tbrCounts.GetValueOrDefault(b.Id, 0);
                score += (tbrCount * 10);

                if (b.Ean != null && b.Ean.StartsWith("97880")) score += 10;

                return score;
            })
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

    [HttpGet("dating")]
    public async Task<IActionResult> GetDatingBooks()
    {
        // 1. Získáme pool TOP 100 nejpopulárnějších knih
        var popularBookIds = await db.user_books
            .GroupBy(ub => ub.BookId)
            .OrderByDescending(g => g.Count())
            .Select(g => g.Key)
            .Take(100)
            .ToListAsync();

        // Náhodně z nich vybereme 15 jako "jistotu kvality"
        var selectedPopularIds = popularBookIds.OrderBy(x => Guid.NewGuid()).Take(15).ToList();

        // 2. Dotáhneme k nim data z DB
        var popularBooks = await db.Books
            .Include(b => b.BookAuthors).ThenInclude(ba => ba.Author)
            .Where(b => selectedPopularIds.Contains(b.Id))
            .Where(b => !string.IsNullOrWhiteSpace(b.ImageUrl)
                     && !string.IsNullOrWhiteSpace(b.Description)
                     && !b.ImageUrl.Contains(".gif")
                     && !b.ImageUrl.Contains("ArticleCoversOld"))
            .ToListAsync();

        // 3. Zbytek (35 knih) dotáhneme ÚPLNĚ náhodně ze zbytku databáze (sekce "objevování")
        var randomBooks = await db.Books
            .Include(b => b.BookAuthors).ThenInclude(ba => ba.Author)
            .Where(b => b.Ean != null && (b.Ean.StartsWith("978") || b.Ean.StartsWith("979")))
            .Where(b => !string.IsNullOrWhiteSpace(b.ImageUrl)
                     && !string.IsNullOrWhiteSpace(b.Description)
                     && !b.ImageUrl.Contains(".gif")
                     && !b.ImageUrl.Contains("ArticleCoversOld"))
            .Where(b => !selectedPopularIds.Contains(b.Id)) // Ať nemáme duplicity
            .OrderBy(b => Guid.NewGuid()) // V EF Core se toto přeloží jako náhodné řazení přímo v DB
            .Take(35)
            .ToListAsync();

        // 4. Spojíme populární a náhodné dohromady a ještě jednou je zamícháme, 
        // aby uživatel nepoznal, z jakého koše karta vypadla
        var finalMix = popularBooks.Concat(randomBooks)
            .OrderBy(x => Guid.NewGuid())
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
            .ToList();

        return Ok(finalMix);
    }

    [AllowAnonymous]
    [HttpGet("cover/{ean}")]
    public async Task<IActionResult> GetCover(string ean)
    {
        if (string.IsNullOrWhiteSpace(ean) || ean.Length > 20 || !Regex.IsMatch(ean, @"^[a-zA-Z0-9]+$"))
        {
            return BadRequest("Neplatný formát EAN.");
        }

        var baseDir = Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "covers"));
        var cachePath = Path.GetFullPath(Path.Combine(baseDir, $"{ean}.jpg"));
        var notFoundPath = Path.GetFullPath(Path.Combine(baseDir, $"{ean}.notfound"));

        if (!cachePath.StartsWith(baseDir, StringComparison.OrdinalIgnoreCase))
        {
            return Forbid();
        }

        if (System.IO.File.Exists(notFoundPath))
        {
            Response.Headers.Append("X-Image-Source", "Negative-Cache");
            return NotFound();
        }

        if (System.IO.File.Exists(cachePath))
        {
            System.IO.File.SetLastAccessTimeUtc(cachePath, DateTime.UtcNow);
            Response.Headers.Append("X-Image-Source", "Local-Cache");
            return File(await System.IO.File.ReadAllBytesAsync(cachePath), "image/jpeg");
        }

        var client = httpClientFactory.CreateClient();
        client.Timeout = TimeSpan.FromSeconds(5);
        client.DefaultRequestHeaders.Add("Referer", "https://www.ctuvemeste.cz/");
        client.DefaultRequestHeaders.Add("User-Agent", "CtuApp-Bot/1.0");

        var dbBook = await db.Books.FirstOrDefaultAsync(b => b.Ean == ean);
        if (dbBook != null && !string.IsNullOrEmpty(dbBook.ImageUrl))
        {
            // ZMĚNA: Metoda nyní vrací bezpečnou IP adresu, abychom se vyhnuli druhému překladu DNS
            var safeIp = await GetSafeIpAddressAsync(dbBook.ImageUrl);
            if (safeIp != null && Uri.TryCreate(dbBook.ImageUrl, UriKind.Absolute, out var originalUri))
            {
                try
                {
                    // Vytvoříme request přímo na ověřenou IP adresu a podvrhneme hlavičku Host
                    var request = new HttpRequestMessage(HttpMethod.Get, $"https://{safeIp}{originalUri.PathAndQuery}");
                    request.Headers.Host = originalUri.Host;

                    var response = await client.SendAsync(request);
                    if (response.IsSuccessStatusCode)
                    {
                        Response.Headers.Append("X-Image-Source", "Database-Url");
                        return await SaveAndReturnImage(response, cachePath);
                    }
                }
                catch { } // Fail silent, zkusíme další fallbacky
            }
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
                        var safeGoogleIp = await GetSafeIpAddressAsync(imgUrl);
                        if (safeGoogleIp != null && Uri.TryCreate(imgUrl, UriKind.Absolute, out var gUri))
                        {
                            try
                            {
                                var request = new HttpRequestMessage(HttpMethod.Get, $"https://{safeGoogleIp}{gUri.PathAndQuery}");
                                request.Headers.Host = gUri.Host;
                                var imgResponse = await client.SendAsync(request);

                                Response.Headers.Append("X-Image-Source", "GoogleBooks");
                                return await SaveAndReturnImage(imgResponse, cachePath);
                            }
                            catch { }
                        }
                    }
                }
            }
        }
        System.IO.File.Create(notFoundPath).Dispose();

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

    private async Task<string?> GetSafeIpAddressAsync(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)) return null;
        if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) return null;
        if (uri.IsLoopback) return null;

        try
        {
            var addresses = await Dns.GetHostAddressesAsync(uri.Host);
            foreach (var ip in addresses)
            {
                byte[] bytes = ip.GetAddressBytes();

                if (ip.AddressFamily == AddressFamily.InterNetwork) // IPv4
                {
                    if (bytes[0] == 10 ||
                       (bytes[0] == 172 && bytes[1] >= 16 && bytes[1] <= 31) ||
                       (bytes[0] == 192 && bytes[1] == 168) ||
                       bytes[0] == 127 ||
                       (bytes[0] == 169 && bytes[1] == 254))
                    {
                        return null; // Zjištěna interní adresa
                    }
                }
                else if (ip.AddressFamily == AddressFamily.InterNetworkV6) // IPv6
                {
                    if (ip.IsIPv6LinkLocal || ip.IsIPv6SiteLocal || ip.Equals(IPAddress.IPv6Loopback))
                    {
                        return null; // Zjištěna interní adresa
                    }
                }

                // Pokud narazíme na první bezpečnou adresu, vrátíme ji jako string pro použití
                return ip.ToString();
            }
        }
        catch
        {
            return null;
        }

        return null;
    }
    // Pomocná třída pro příjem dat (aby se to netlouklo s plain textem)
    public class ReportBookDto
    {
        public string Title { get; set; } = string.Empty;
    }

    [HttpPost("report")]
    public async Task<IActionResult> ReportMissingBook([FromBody] ReportBookDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.Title) || dto.Title.Length > 150)
            return BadRequest("Neplatný nebo příliš dlouhý název.");

        var deviceId = User.FindFirstValue("DeviceId");
        if (string.IsNullOrEmpty(deviceId))
            return Unauthorized();

        var titleLower = dto.Title.ToLower().Trim();

        // Ochrana proti spamu a duplicitám: 
        // Pokud toto zařízení už tuto knihu nahlásilo a ještě není vyřešena, ignorujeme to.
        var alreadyReported = await db.ReportedBooks
            .AnyAsync(r => r.DeviceId == deviceId && r.Title.ToLower() == titleLower && !r.IsResolved);

        if (alreadyReported)
            return Ok(); // Vracíme 200 OK, ať si uživatel na frontendu myslí, že se to poslalo.

        db.ReportedBooks.Add(new ReportedBook
        {
            Title = dto.Title.Trim(),
            DeviceId = deviceId
        });

        await db.SaveChangesAsync();

        return Ok();
    }
}