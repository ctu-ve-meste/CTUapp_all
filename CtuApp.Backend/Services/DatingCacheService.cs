using CtuApp.Backend.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace CtuApp.Backend.Services;

public class DatingCacheService(AppDbContext db, IMemoryCache cache, ILogger<DatingCacheService> logger)
{
    public async Task RefreshCacheAsync(CancellationToken ct = default)
    {
        logger.LogInformation("Generuji noční cache pro seznamku...");

        // Společný základní dotaz pro vyfiltrování "čistých" knih
        var baseQuery = db.Books
            .Where(b => b.Ean != null && (b.Ean.StartsWith("978") || b.Ean.StartsWith("979")))
            .Where(b => !string.IsNullOrWhiteSpace(b.ImageUrl)
                     && !string.IsNullOrWhiteSpace(b.Description)
                     && !b.ImageUrl.Contains(".gif")
                     && !b.ImageUrl.Contains("ArticleCoversOld"));

        // 1. Všechna validní ID (pro random výběr)
        var validBookIds = await baseQuery.Select(b => b.Id).ToListAsync(ct);

        // 2. 100 nejnovějších ID (pro freshness kvótu)
        var recentBookIds = await baseQuery
            .OrderByDescending(b => b.CreatedAt)
            .Select(b => b.Id)
            .Take(100)
            .ToListAsync(ct);

        cache.Set("DatingValidBookIds", validBookIds, TimeSpan.FromHours(24));
        cache.Set("DatingRecentBookIds", recentBookIds, TimeSpan.FromHours(24));

        logger.LogInformation("Cache pro seznamku naplněna (Validní: {Count}, Novinky: {RecentCount}).", validBookIds.Count, recentBookIds.Count);
    }
}