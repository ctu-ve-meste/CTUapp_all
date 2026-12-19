using CtuApp.Backend.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace CtuApp.Backend.Services;

/// <summary>
/// Připravuje v paměti hotové knihy (včetně autorů) pro seznamku.
/// Disk VPS je tak pomalý (náhodné čtení ~0,3 s/stránka), že i načtení 50 knih podle ID trvá desítky sekund,
/// proto request do DB pro knihy vůbec nesahá a jen vybírá z tohoto poolu.
/// </summary>
public class DatingCacheService(AppDbContext db, IMemoryCache cache, ILogger<DatingCacheService> logger)
{
    public const string PoolKey = "DatingBookPool";
    public const string RecentKey = "DatingRecentBooks";

    // Kolik náhodných knih držet v paměti (~3000 × pár kB = jednotky MB RAM).
    private const int PoolSize = 3000;
    private const double SampleFraction = 0.06; // ~6 % z validních knih (filtr: ISBN, obálka, popis) ≈ 4000 kandidátů

    // Navíc ke vzorku: další knihy autorů, které mají uživatelé v poličkách, aby doporučování mělo z čeho vybírat.
    private const int ExtraBooksPerAuthor = 10;
    private const int ExtraBooksMax = 1500;

    public async Task RefreshCacheAsync(CancellationToken ct = default)
    {
        logger.LogInformation("Generuji cache pro seznamku...");
        var sw = System.Diagnostics.Stopwatch.StartNew();

        // Společný základní dotaz pro vyfiltrování "čistých" knih
        var baseQuery = db.Books
            .AsNoTracking()
            .Where(b => b.Ean != null && (b.Ean.StartsWith("978") || b.Ean.StartsWith("979")))
            .Where(b => !string.IsNullOrWhiteSpace(b.ImageUrl)
                     && !string.IsNullOrWhiteSpace(b.Description)
                     && !b.ImageUrl.Contains(".gif")
                     && !b.ImageUrl.Contains("ArticleCoversOld"));

        // Dotazy čtou celou tabulku knih; na pomalém disku to trvá minuty, výchozí timeout 30 s by je shodil.
        db.Database.SetCommandTimeout(TimeSpan.FromMinutes(30));

        // 1. Náhodný vzorek knih jedním sekvenčním průchodem tabulkou (random() se vyhodnocuje po řádcích).
        //    Autory se tady záměrně nejoinují: join po jednotlivých knihách = tisíce náhodných čtení disku.
        var pool = await ProjectWithoutAuthors(baseQuery.Where(b => EF.Functions.Random() < SampleFraction))
            .Take(PoolSize)
            .ToListAsync(ct);

        // 2. 100 nejnovějších knih (pro freshness kvótu)
        var recent = await ProjectWithoutAuthors(baseQuery.OrderByDescending(b => b.CreatedAt).Take(100))
            .ToListAsync(ct);

        // 2b. Další knihy autorů z poliček (doporučování podle autora). Do poolu se přidají mimo náhodný vzorek.
        var shelfAuthorIds = await db.user_books.AsNoTracking()
            .SelectMany(ub => ub.Book!.BookAuthors.Select(ba => ba.AuthorId))
            .Distinct()
            .ToListAsync(ct);
        if (shelfAuthorIds.Count > 0)
        {
            var links = await db.BookAuthors.AsNoTracking()
                .Where(ba => shelfAuthorIds.Contains(ba.AuthorId))
                .Select(ba => new { ba.BookId, ba.AuthorId })
                .ToListAsync(ct);
            var extraIds = links
                .GroupBy(l => l.AuthorId)
                .SelectMany(g => g.Select(l => l.BookId).OrderByDescending(id => id).Take(ExtraBooksPerAuthor))
                .Distinct()
                .Take(ExtraBooksMax)
                .ToList();
            var have = pool.Select(b => b.Id).ToHashSet();
            extraIds.RemoveAll(have.Contains);
            if (extraIds.Count > 0)
            {
                var extra = await ProjectWithoutAuthors(baseQuery.Where(b => extraIds.Contains(b.Id))).ToListAsync(ct);
                pool.AddRange(extra);
                logger.LogInformation("Do cache seznamky přidáno {Count} knih autorů z poliček.", extra.Count);
            }
        }

        // 3. Autoři: celá vazební tabulka + autoři najednou (hash join dvou sekvenčních scanů, pár MB),
        //    pak přiřazení v paměti jen pro vybrané knihy.
        var wanted = pool.Select(b => b.Id).Concat(recent.Select(b => b.Id)).ToHashSet();
        var authorsByBook = new Dictionary<int, List<AuthorDto>>();
        await foreach (var row in db.BookAuthors.AsNoTracking()
                           .Select(ba => new { ba.BookId, ba.Author.Id, ba.Author.Name })
                           .AsAsyncEnumerable()
                           .WithCancellation(ct))
        {
            if (!wanted.Contains(row.BookId)) continue;
            if (!authorsByBook.TryGetValue(row.BookId, out var list))
                authorsByBook[row.BookId] = list = new List<AuthorDto>();
            list.Add(new AuthorDto { Id = row.Id, Name = row.Name });
        }
        foreach (var b in pool.Concat(recent))
            b.Authors = authorsByBook.TryGetValue(b.Id, out var a) ? a : new List<AuthorDto>();

        // Bez expirace: data platí, dokud je worker nenahradí čerstvými.
        cache.Set(PoolKey, pool);
        cache.Set(RecentKey, recent);

        logger.LogInformation("Cache pro seznamku naplněna za {Seconds:F0} s (Pool: {Count}, Novinky: {RecentCount}).",
            sw.Elapsed.TotalSeconds, pool.Count, recent.Count);
    }

    private static IQueryable<BookDto> ProjectWithoutAuthors(IQueryable<Book> query) =>
        query.Select(b => new BookDto
        {
            Id = b.Id,
            Ean = b.Ean,
            Title = b.Title,
            Description = b.Description,
            ImageUrl = b.ImageUrl,
            Publisher = b.Publisher,
            Series = b.Series
        });
}
