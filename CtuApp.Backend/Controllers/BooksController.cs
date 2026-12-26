using CtuApp.Backend.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using System.Security.Claims;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace CtuApp.Backend.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class BooksController(AppDbContext db, IConfiguration config, ILogger<BooksController> logger, IHttpClientFactory httpClientFactory, IMemoryCache cache, CtuApp.Backend.Services.CoverAvailability covers) : ControllerBase
{
    private readonly string _apiKey = config["GoogleBooks:ApiKey"]
        ?? throw new InvalidOperationException("Chybí Google API klíč v konfiguraci!");

    [HttpGet("search")]
    public async Task<IActionResult> SearchBooks([FromQuery] string query, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(query) || query.Length > 100)
            return BadRequest("Invalid query.");

        var queryLower = query.ToLower().Trim();
        // % a _ jsou v LIKE zástupné znaky – bez escapování by dotaz „%“ vrátil celou databázi.
        var pattern = $"%{EscapeLike(query)}%";

        // 1. Samostatný dotaz na autory - zafunguje GIN index IX_authors_Name
        var authorBookIds = await db.BookAuthors
            .AsNoTracking()
            .Where(ba => EF.Functions.ILike(ba.Author.Name, pattern, LikeEscape))
            .Select(ba => ba.BookId)
            .Distinct()
            .ToListAsync(ct);

        // 2. Hlavní dotaz - zafunguje GIN index na Title, Series a B-Tree na Ean a Id
        var books = await db.Books
            .AsNoTracking()
            .Include(b => b.BookAuthors).ThenInclude(ba => ba.Author)
            .Where(b => EF.Functions.ILike(b.Title, pattern, LikeEscape)
                     || EF.Functions.ILike(b.Series, pattern, LikeEscape)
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
            // Knihy bez obálky až na konec (nahlášená chyba); uvnitř skupin platí původní skóre.
            .OrderBy(b => covers.Rank(b.Ean, b.ImageUrl))
            .ThenByDescending(b =>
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

    /// <summary>Jak dlouho se odmítnutá kniha v Seznamce nenabízí a ovlivňuje skóre.</summary>
    private static readonly TimeSpan SkipRetention = TimeSpan.FromDays(180);
    private const int MaxSkipsPerDevice = 5000;

    [HttpGet("dating")]
    public async Task<IActionResult> GetDatingBooks(CancellationToken ct)
    {
        var deviceId = User.FindFirstValue("DeviceId");

        // 1. Hotové knihy drží v paměti DatingCacheWarmupWorker (po startu a každých 12 h).
        //    Request do DB pro knihy nesahá: na pomalém disku VPS trvá i načtení 50 knih podle ID desítky sekund
        //    a klient to po ~10 s vzdá. Výjimka je polička uživatele (jednotky až desítky knih).
        if (!cache.TryGetValue(Services.DatingCacheService.PoolKey, out List<BookDto>? pool) || pool == null || pool.Count == 0)
        {
            Response.Headers.RetryAfter = "120";
            return StatusCode(StatusCodes.Status503ServiceUnavailable, "Seznamka se právě připravuje, zkus to za pár minut.");
        }
        var recent = cache.Get<List<BookDto>>(Services.DatingCacheService.RecentKey) ?? new List<BookDto>();

        var excluded = new HashSet<int>();
        var signals = new List<Services.TasteSignal>();

        if (!string.IsNullOrEmpty(deviceId))
        {
            var shelf = await db.user_books
                .AsNoTracking()
                .Where(ub => ub.DeviceId == deviceId)
                .Select(ub => new
                {
                    ub.BookId,
                    ub.Status,
                    ub.AddedAt,
                    ub.StartedAt,
                    ub.FinishedAt,
                    Book = new BookDto
                    {
                        Id = ub.BookId,
                        Description = ub.Book!.Description,
                        Publisher = ub.Book.Publisher,
                        Series = ub.Book.Series,
                        Authors = ub.Book.BookAuthors.Select(ba => new AuthorDto { Id = ba.AuthorId, Name = ba.Author.Name }).ToList()
                    }
                })
                .ToListAsync(ct);
            foreach (var row in shelf)
            {
                excluded.Add(row.BookId);
                var weight = Services.DatingRecommender.WeightForStatus(row.Status)
                    * Services.DatingRecommender.Decay(row.FinishedAt ?? row.StartedAt ?? row.AddedAt, DateTime.UtcNow);
                signals.Add(new Services.TasteSignal(row.Book, weight));
            }

            var since = DateTime.UtcNow - SkipRetention;
            var skipped = await db.DatingSkips
                .AsNoTracking()
                .Where(d => d.DeviceId == deviceId && d.SkippedAt >= since)
                .Select(d => d.BookId)
                .ToListAsync(ct);
            excluded.UnionWith(skipped);

            // Autory a sérii odmítnutých knih zná jen cache; kniha, která v ní už není, se do profilu nezapočítá.
            if (skipped.Count > 0)
            {
                var skippedSet = skipped.ToHashSet();
                foreach (var b in pool.Concat(recent).Where(b => skippedSet.Contains(b.Id)).DistinctBy(b => b.Id))
                    signals.Add(new Services.TasteSignal(b, Services.DatingRecommender.WeightSkipped));
            }
        }

        var profile = Services.DatingRecommender.BuildProfile(signals);
        return Ok(Services.DatingRecommender.Select(pool, recent, profile, excluded, Random.Shared));
    }

    /// <summary>Swipe doleva v Seznamce: kniha se už nenabídne a sníží skóre svého autora a série.</summary>
    [HttpPost("dating/skip/{bookId:int}")]
    public async Task<IActionResult> SkipDatingBook(int bookId, CancellationToken ct)
    {
        var deviceId = User.FindFirstValue("DeviceId");
        if (string.IsNullOrEmpty(deviceId) || bookId <= 0) return BadRequest();

        var since = DateTime.UtcNow - SkipRetention;
        // Uklidit staré záznamy zařízení a hlídat strop (ochrana proti zahlcení tabulky).
        await db.DatingSkips.Where(d => d.DeviceId == deviceId && d.SkippedAt < since).ExecuteDeleteAsync(ct);
        if (await db.DatingSkips.CountAsync(d => d.DeviceId == deviceId, ct) >= MaxSkipsPerDevice)
            return NoContent();

        if (!await db.DatingSkips.AnyAsync(d => d.DeviceId == deviceId && d.BookId == bookId, ct))
        {
            db.DatingSkips.Add(new DatingSkip { DeviceId = deviceId, BookId = bookId });
            try { await db.SaveChangesAsync(ct); }
            catch (DbUpdateException) { /* souběžný duplicitní swipe: unikátní index, nic se neděje */ }
        }
        return NoContent();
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
            // Negativní cache platí jen omezeně dlouho – zdroje obálky časem doplní
            if (DateTime.UtcNow - System.IO.File.GetLastWriteTimeUtc(notFoundPath) < NegativeCoverCacheTtl)
            {
                covers.MarkMissing(ean);
                Response.Headers.Append("X-Image-Source", "Negative-Cache");
                return NotFound();
            }
            TryDelete(notFoundPath);
            covers.Forget(ean);
        }

        if (System.IO.File.Exists(cachePath))
        {
            System.IO.File.SetLastAccessTimeUtc(cachePath, DateTime.UtcNow);
            covers.MarkFound(ean);
            Response.Headers.Append("X-Image-Source", "Local-Cache");
            return File(await System.IO.File.ReadAllBytesAsync(cachePath, ct), "image/jpeg");
        }
        var client = httpClientFactory.CreateClient("SafeImageFetch");
        client.Timeout = TimeSpan.FromSeconds(5);

        client.DefaultRequestHeaders.Remove("Referer");
        client.DefaultRequestHeaders.Add("Referer", "https://www.ctuvemeste.cz/");
        client.DefaultRequestHeaders.Add("User-Agent", "CtuApp-Bot/1.0");
    
        // Propojení tokenů - pokud ct zruší uživatel (odpojení), nebo cts zrušíme my po nalezení obálky
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var tasks = new List<Task<(byte[]? Bytes, string Source)>>();

        var dbBook = await db.Books.AsNoTracking().FirstOrDefaultAsync(b => b.Ean == ean, ct);
        if (dbBook != null && !string.IsNullOrEmpty(dbBook.ImageUrl))
        {
            tasks.Add(FetchFromDatabaseUrlAsync(client, dbBook.ImageUrl, cts.Token));
        }

        tasks.Add(FetchFromOpenLibraryAsync(client, ean, cts.Token));

        tasks.Add(FetchFromObalkyKnihAsync(client, ean, cts.Token));

        tasks.Add(FetchFromGoogleBooksAsync(client, ean, _apiKey, cts.Token));

        // true, když některý zdroj selhal přechodně (timeout, síť, 5xx/429) nebo klient spojení přerušil –
        // pak nevíme jistě, že obálka neexistuje, a negativní cache se NESMÍ zapsat
        bool transientFailure = false;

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
                    covers.MarkFound(ean);
                    return await SaveAndReturnImage(result.Bytes, cachePath, ct);
                }
            }
            catch (OperationCanceledException)
            {
                // Timeout zdroje (HttpClient.Timeout) nebo přerušení klientem – výsledek není jistý
                transientFailure = true;
            }
            catch (Exception)
            {
                // Specifický zdroj selhal (síť, DNS, 5xx…), smyčka pokračuje dalším – výsledek není jistý
                transientFailure = true;
            }
        }

        if (transientFailure || ct.IsCancellationRequested)
        {
            // Dřív se i v tomto případě zapsal trvalý .notfound a kniha už obálku nikdy nedostala
            // (např. po výpadku serveru nebo když aplikace stahování při swipu zrušila).
            Response.Headers.Append("X-Image-Source", "Temporarily-Unavailable");
            return NotFound();
        }

        System.IO.File.Create(notFoundPath).Dispose();
        covers.MarkMissing(ean);
        Response.Headers.Append("X-Image-Source", "None-Found-In-Chain");
        return NotFound();
    }

    private const string LikeEscape = "\\";

    private static string EscapeLike(string value) =>
        value.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");

    // Jak dlouho platí „tahle kniha obálku nemá“ (pak se zdroje zkusí znovu)
    private static readonly TimeSpan NegativeCoverCacheTtl = TimeSpan.FromDays(7);

    private static void TryDelete(string path)
    {
        try { System.IO.File.Delete(path); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    // 5xx, 408 a 429 znamenají „zdroj teď nemůže“, ne „obálka neexistuje“ → přechodná chyba (výjimka)
    private static void ThrowIfTransient(HttpResponseMessage response)
    {
        int code = (int)response.StatusCode;
        if (code >= 500 || code == 408 || code == 429)
            throw new HttpRequestException($"Transient status {code}", null, response.StatusCode);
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

    private static bool IsFetchableExternalUrl(string? url, out Uri? uri)
    {
        uri = null;
        if (string.IsNullOrWhiteSpace(url)) return false;
        if (!Uri.TryCreate(url, UriKind.Absolute, out uri)) return false;
        if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) return false;
        if (uri.IsLoopback) return false;
        return true;
    }

    private async Task<(byte[]? Bytes, string Source)> FetchFromDatabaseUrlAsync(HttpClient client, string imageUrl, CancellationToken ct)
    {
        // Skutečná SSRF ochrana (validace cílové IP těsně před připojením) zajišťuje
        // ConnectCallback nastavený na klientu "SafeImageFetch" - viz SsrfProtection.ConnectAsync.
        if (IsFetchableExternalUrl(imageUrl, out var uri))
        {
            var response = await client.GetAsync(uri, ct);
            ThrowIfTransient(response);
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
        ThrowIfTransient(response);
        if (response.IsSuccessStatusCode && (response.Content.Headers.ContentLength ?? 0) > 500)
        {
            return (await response.Content.ReadAsByteArrayAsync(ct), "OpenLibrary");
        }
        return (null, string.Empty);
    }

    private async Task<(byte[]? Bytes, string Source)> FetchFromObalkyKnihAsync(HttpClient client, string ean, CancellationToken ct)
    {
        var response = await client.GetAsync($"https://cache.obalkyknih.cz/api/cover?isbn={ean}", ct);
        ThrowIfTransient(response);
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
        ThrowIfTransient(response);
        if (response.IsSuccessStatusCode)
        {
            var json = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken: ct);
            if (json.TryGetProperty("items", out var items) && items.GetArrayLength() > 0)
            {
                var volumeInfo = items[0].GetProperty("volumeInfo");
                if (volumeInfo.TryGetProperty("imageLinks", out var links) && links.TryGetProperty("thumbnail", out var thumb))
                {
                    var imgUrl = thumb.GetString()?.Replace("http://", "https://");
                    if (IsFetchableExternalUrl(imgUrl, out var gUri))
                    {
                        var imgResponse = await client.GetAsync(gUri, ct);
                        if (imgResponse.IsSuccessStatusCode)
                        {
                            return (await imgResponse.Content.ReadAsByteArrayAsync(ct), "GoogleBooks");
                        }
                    }
                }
            }
        }
        return (null, string.Empty);
    }

    public class ReportBookDto
    {
        public string Title { get; set; } = string.Empty;
    }

    [HttpPost("report")]
    public async Task<IActionResult> ReportMissingBook([FromBody] ReportBookDto dto, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(dto.Title) || dto.Title.Length > 150)
            return BadRequest("Neplatný nebo příliš dlouhý název.");

        var deviceId = User.FindFirstValue("DeviceId");
        if (string.IsNullOrEmpty(deviceId))
            return Unauthorized();

        await using var tx = await CtuApp.Backend.Services.IdentitySessions.BeginAsync(db, User, ct);
        if (tx is null) return Unauthorized();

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

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return Ok();
    }
}