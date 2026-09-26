using CtuApp.Backend.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using System.Net;
using System.Net.Sockets;
using System.Security.Claims;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace CtuApp.Backend.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class BooksController(AppDbContext db, IConfiguration config, ILogger<BooksController> logger, IHttpClientFactory httpClientFactory, IMemoryCache cache) : ControllerBase
{
    private readonly string _apiKey = config["GoogleBooks:ApiKey"]
        ?? throw new InvalidOperationException("Chybí Google API klíč v konfiguraci!");

    [HttpGet("search")]
    public async Task<IActionResult> SearchBooks([FromQuery] string query, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(query) || query.Length > 100)
            return BadRequest("Invalid query.");

        var queryLower = query.ToLower().Trim();

        // 1. Samostatný dotaz na autory - zafunguje GIN index IX_authors_Name
        var authorBookIds = await db.BookAuthors
            .AsNoTracking()
            .Where(ba => EF.Functions.ILike(ba.Author.Name, $"%{query}%"))
            .Select(ba => ba.BookId)
            .Distinct()
            .ToListAsync(ct);

        // 2. Hlavní dotaz - zafunguje GIN index na Title, Series a B-Tree na Ean a Id
        var books = await db.Books
            .AsNoTracking()
            .Include(b => b.BookAuthors).ThenInclude(ba => ba.Author)
            .Where(b => EF.Functions.ILike(b.Title, $"%{query}%")
                     || EF.Functions.ILike(b.Series, $"%{query}%")
                     || b.Ean == query
                     || authorBookIds.Contains(b.Id)) // Tady se spojí ten výsledek z autorů
            .Where(b => b.Ean != null && (b.Ean.StartsWith("978") || b.Ean.StartsWith("979")))
            .ToListAsync(ct);

        if (!books.Any())
            return Ok(new List<BookDto>());

        var bookIds = books.Select(b => b.Id).ToList();
        var tbrCounts = await db.user_books
            .AsNoTracking()
            .Where(ub => bookIds.Contains(ub.BookId))
            .GroupBy(ub => ub.BookId)
            .Select(g => new { BookId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.BookId, x => x.Count, ct);

        ct.ThrowIfCancellationRequested();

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

                // 2. ZMĚNA: Přidání bodů za shodu ve jméně autora (hodnota 70 ji dá vysoko, ale nepřebije přesnou shodu názvu)
                if (b.BookAuthors.Any(ba => ba.Author.Name != null && ba.Author.Name.ToLower().Contains(queryLower)))
                    score += 70;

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
    public async Task<IActionResult> GetBookDetail(int id, CancellationToken ct)
    {
        var book = await db.Books
            .AsNoTracking()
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
            .FirstOrDefaultAsync(ct);

        if (book == null) return NotFound();
        return Ok(book);
    }

    // Přidej tento zámek někam nahoru do třídy BooksController:
    private static readonly SemaphoreSlim _cacheLock = new SemaphoreSlim(1, 1);

    [HttpGet("dating")]
    public async Task<IActionResult> GetDatingBooks(CancellationToken ct)
    {
        var deviceId = User.FindFirstValue("DeviceId");
        var userBookIds = new HashSet<int>();

        if (!string.IsNullOrEmpty(deviceId))
        {
            var ids = await db.user_books
                .AsNoTracking()
                .Where(ub => ub.DeviceId == deviceId)
                .Select(ub => ub.BookId)
                .ToListAsync(ct);
            userBookIds = ids.ToHashSet();
        }

        // 1. ZÁMEK: Prevence Cache Stampede (Stáda slonů)
        if (!cache.TryGetValue("DatingValidBookIds", out List<int>? validBookIds) || validBookIds == null ||
            !cache.TryGetValue("DatingRecentBookIds", out List<int>? recentBookIds) || recentBookIds == null)
        {
            await _cacheLock.WaitAsync(ct);
            try
            {
                if (!cache.TryGetValue("DatingValidBookIds", out validBookIds) || validBookIds == null ||
                    !cache.TryGetValue("DatingRecentBookIds", out recentBookIds) || recentBookIds == null)
                {
                    var baseQuery = db.Books
                        .AsNoTracking()
                        .Where(b => b.Ean != null && (b.Ean.StartsWith("978") || b.Ean.StartsWith("979")))
                        .Where(b => !string.IsNullOrWhiteSpace(b.ImageUrl)
                                 && !string.IsNullOrWhiteSpace(b.Description)
                                 && !b.ImageUrl.Contains(".gif")
                                 && !b.ImageUrl.Contains("ArticleCoversOld"));

                    validBookIds = await baseQuery.Select(b => b.Id).ToListAsync(ct);
                    recentBookIds = await baseQuery.OrderByDescending(b => b.CreatedAt).Select(b => b.Id).Take(100).ToListAsync(ct);

                    cache.Set("DatingValidBookIds", validBookIds, TimeSpan.FromHours(12));
                    cache.Set("DatingRecentBookIds", recentBookIds, TimeSpan.FromHours(12));
                }
            }
            finally
            {
                _cacheLock.Release();
            }
        }

        // 2. FÁZE 0: Výběr 15 novinek (100 prvků Guid.NewGuid() utáhne)
        var selectedRecentIds = recentBookIds
            .Where(id => !userBookIds.Contains(id))
            .OrderBy(x => Guid.NewGuid())
            .Take(15)
            .ToList();

        // 3. O(1) VÝBĚR: Ochrana procesoru (nahrazuje OrderBy nad 179k položkami)
        var rnd = new Random();
        var randomIdsToFetch = new HashSet<int>();

        var excludedIds = new HashSet<int>(userBookIds);
        excludedIds.UnionWith(selectedRecentIds);

        int maxAttempts = 200;
        int attempts = 0;
        while (randomIdsToFetch.Count < 35 && attempts < maxAttempts && validBookIds.Count > 0)
        {
            attempts++;
            int randomIndex = rnd.Next(validBookIds.Count);
            int pickedId = validBookIds[randomIndex];

            if (!excludedIds.Contains(pickedId))
            {
                randomIdsToFetch.Add(pickedId);
            }
        }

        var finalIdsToFetch = selectedRecentIds.Concat(randomIdsToFetch).ToList();

        // 4. CLAUDŮV FIX: Čistá SQL projekce bez zničujícího JOINu (Odstraněno .Include)
        var finalBooks = await db.Books
            .AsNoTracking()
            .Where(b => finalIdsToFetch.Contains(b.Id))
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
            .ToListAsync(ct);

        // Bleskové zamíchání finálních 50 prvků v RAM
        return Ok(finalBooks.OrderBy(x => Guid.NewGuid()).ToList());
    }
    [AllowAnonymous]
    [HttpGet("cover/{ean}")]
    public async Task<IActionResult> GetCover(string ean, CancellationToken ct)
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
            return File(await System.IO.File.ReadAllBytesAsync(cachePath, ct), "image/jpeg");
        }

        var client = httpClientFactory.CreateClient();
        client.Timeout = TimeSpan.FromSeconds(5);
        client.DefaultRequestHeaders.Add("Referer", "https://www.ctuvemeste.cz/");
        client.DefaultRequestHeaders.Add("User-Agent", "CtuApp-Bot/1.0 (+https://www.ctuvemeste.cz; kontakt: tobiasotta09@gmail.com)");

        // Propojení tokenů - pokud ct zruší uživatel (odpojení), nebo cts zrušíme my po nalezení obálky
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var tasks = new List<Task<(byte[]? Bytes, string Source)>>();

        var dbBook = await db.Books.AsNoTracking().FirstOrDefaultAsync(b => b.Ean == ean, ct);
        if (dbBook != null && !string.IsNullOrEmpty(dbBook.ImageUrl))
        {
            // TODO: [TOS BLOKER] Obálky stažené z libovolné URL v DB (Euromedia/Kosmas feedy) nemají
            // ověřenou licenci k reprodukci. Před produkčním nasazením ověřit u distributorů
            // (Euromedia, Kosmas), zda smlouva o feedu zahrnuje i právo obálky takto zobrazovat/cachovat.
            tasks.Add(FetchFromDatabaseUrlAsync(client, dbBook.ImageUrl, cts.Token));
        }

        tasks.Add(FetchFromOpenLibraryAsync(client, ean, cts.Token));

        // TODO: [TOS BLOKER] ObalkyKnih.cz vyžaduje pro produkční/komerční nasazení licenční
        // ujednání s Národní knihovnou ČR (provozovatel), viz https://cache.obalkyknih.cz/licence.
        // Než bude smlouva uzavřena, zdroj je vypnutý. Kontaktovat: Národní knihovna ČR / Knihovny.cz,
        // e-mail dle https://obalkyknih.cz (sekce Kontakt), a popsat rozsah použití (mobilní appka,
        // odhadovaný počet requestů/den) pro přidělení API klíče a podmínek užití.
        // tasks.Add(FetchFromObalkyKnihAsync(client, ean, cts.Token));

        tasks.Add(FetchFromGoogleBooksAsync(client, ean, _apiKey, cts.Token));

        while (tasks.Count > 0)
        {
            var finishedTask = await Task.WhenAny(tasks);
            tasks.Remove(finishedTask);

            try
            {
                var result = await finishedTask;
                if (result.Bytes != null && result.Bytes.Length > 0)
                {
                    cts.Cancel(); // Okamžité zaříznutí ostatních stahování
                    ObserveAbandonedTasks(tasks); // Zamezí neodchyceným HttpRequestException z pořád běžících tasků
                    Response.Headers.Append("X-Image-Source", result.Source);
                    if (result.Source == "GoogleBooks")
                    {
                        await db.Books
                        .Where(b => b.Ean == ean)
                        .ExecuteUpdateAsync(s => s.SetProperty(x => x.CoverSource, "GoogleBooks"), ct);
                    }
                    // Zapisujeme s nadřazeným ct, protože cts je už zrušené
                    return await SaveAndReturnImage(result.Bytes, cachePath, ct);
                }
            }
            catch (OperationCanceledException)
            {
                // Task byl záměrně ukončen, ignorujeme
            }
            catch (Exception)
            {
                // Specifický zdroj selhal, smyčka pokračuje dalším
            }
        }

        System.IO.File.Create(notFoundPath).Dispose();
        Response.Headers.Append("X-Image-Source", "None-Found-In-Chain");
        return NotFound();
    }

    private static void ObserveAbandonedTasks(IEnumerable<Task<(byte[]? Bytes, string Source)>> tasks)
    {
        foreach (var task in tasks)
        {
            _ = task.ContinueWith(t => { _ = t.Exception; }, TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously);
        }
    }

    private async Task<IActionResult> SaveAndReturnImage(byte[] content, string path, CancellationToken ct)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await System.IO.File.WriteAllBytesAsync(path, content, ct);
        return File(content, "image/jpeg");
    }

    private async Task<(byte[]? Bytes, string Source)> FetchFromDatabaseUrlAsync(HttpClient client, string imageUrl, CancellationToken ct)
    {
        var safeIp = await GetSafeIpAddressAsync(imageUrl, ct);
        if (safeIp != null && Uri.TryCreate(imageUrl, UriKind.Absolute, out var uri))
        {
            var request = new HttpRequestMessage(HttpMethod.Get, $"https://{safeIp}{uri.PathAndQuery}");
            request.Headers.Host = uri.Host;
            var response = await client.SendAsync(request, ct);
            if (response.IsSuccessStatusCode)
            {
                return (await response.Content.ReadAsByteArrayAsync(ct), "Database-Url");
            }
        }
        return (null, string.Empty);
    }

    private async Task<(byte[]? Bytes, string Source)> FetchFromOpenLibraryAsync(HttpClient client, string ean, CancellationToken ct)
    {
        var response = await client.GetAsync($"https://covers.openlibrary.org/b/isbn/{ean}-L.jpg?default=404", ct);
        if (response.IsSuccessStatusCode && (response.Content.Headers.ContentLength ?? 0) > 500)
        {
            return (await response.Content.ReadAsByteArrayAsync(ct), "OpenLibrary");
        }
        return (null, string.Empty);
    }

    private async Task<(byte[]? Bytes, string Source)> FetchFromObalkyKnihAsync(HttpClient client, string ean, CancellationToken ct)
    {
        var response = await client.GetAsync($"https://cache.obalkyknih.cz/api/cover?isbn={ean}", ct);
        if (response.IsSuccessStatusCode && (response.Content.Headers.ContentLength ?? 0) > 1000)
        {
            return (await response.Content.ReadAsByteArrayAsync(ct), "ObalkyKnih");
        }
        return (null, string.Empty);
    }

    private async Task<(byte[]? Bytes, string Source)> FetchFromGoogleBooksAsync(HttpClient client, string ean, string apiKey, CancellationToken ct)
    {
        var url = $"https://www.googleapis.com/books/v1/volumes?q=isbn:{ean}&key={apiKey}";
        var response = await client.GetAsync(url, ct);
        if (response.IsSuccessStatusCode)
        {
            var json = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken: ct);
            if (json.TryGetProperty("items", out var items) && items.GetArrayLength() > 0)
            {
                var volumeInfo = items[0].GetProperty("volumeInfo");
                if (volumeInfo.TryGetProperty("imageLinks", out var links) && links.TryGetProperty("thumbnail", out var thumb))
                {
                    var imgUrl = thumb.GetString()?.Replace("http://", "https://");
                    if (!string.IsNullOrEmpty(imgUrl))
                    {
                        var safeGoogleIp = await GetSafeIpAddressAsync(imgUrl, ct);
                        if (safeGoogleIp != null && Uri.TryCreate(imgUrl, UriKind.Absolute, out var gUri))
                        {
                            var request = new HttpRequestMessage(HttpMethod.Get, $"https://{safeGoogleIp}{gUri.PathAndQuery}");
                            request.Headers.Host = gUri.Host;
                            var imgResponse = await client.SendAsync(request, ct);
                            if (imgResponse.IsSuccessStatusCode)
                            {
                                return (await imgResponse.Content.ReadAsByteArrayAsync(ct), "GoogleBooks");
                            }
                        }
                    }
                }
            }
        }
        return (null, string.Empty);
    }

    private async Task<string?> GetSafeIpAddressAsync(string url, CancellationToken ct)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)) return null;
        if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) return null;
        if (uri.IsLoopback) return null;

        try
        {
            var addresses = await Dns.GetHostAddressesAsync(uri.Host, ct);
            foreach (var ip in addresses)
            {
                byte[] bytes = ip.GetAddressBytes();

                if (ip.AddressFamily == AddressFamily.InterNetwork)
                {
                    if (bytes[0] == 10 ||
                       (bytes[0] == 172 && bytes[1] >= 16 && bytes[1] <= 31) ||
                       (bytes[0] == 192 && bytes[1] == 168) ||
                       bytes[0] == 127 ||
                       (bytes[0] == 169 && bytes[1] == 254))
                    {
                        return null;
                    }
                }
                else if (ip.AddressFamily == AddressFamily.InterNetworkV6)
                {
                    if (ip.IsIPv6LinkLocal || ip.IsIPv6SiteLocal || ip.Equals(IPAddress.IPv6Loopback))
                    {
                        return null;
                    }
                }

                return ip.ToString();
            }
        }
        catch
        {
            return null;
        }

        return null;
    }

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

        var alreadyReported = await db.ReportedBooks
            .AnyAsync(r => r.DeviceId == deviceId && r.Title.ToLower() == titleLower && !r.IsResolved);

        if (alreadyReported)
            return Ok();

        db.ReportedBooks.Add(new ReportedBook
        {
            Title = dto.Title.Trim(),
            DeviceId = deviceId
        });

        await db.SaveChangesAsync();

        return Ok();
    }
}