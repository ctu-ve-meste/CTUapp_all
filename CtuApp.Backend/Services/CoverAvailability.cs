using System.Collections.Concurrent;

namespace CtuApp.Backend.Services;

/// <summary>
/// Co backend ví o obálkách knih, aby hledání mohlo knihy bez obálky řadit až na konec.
/// Drží se jen v paměti (žádné File.Exists za každou knihu – disk na VPS je pomalý). Při startu se jednou
/// na pozadí naplní z výpisu <c>wwwroot/covers</c> (<c>{ean}.jpg</c> = obálka je, <c>{ean}.notfound</c> = není)
/// a dál ji aktualizuje <c>GET /api/books/cover/{ean}</c>.
/// </summary>
public sealed class CoverAvailability
{
    /// <summary>Pořadí pro řazení: obálka je známá.</summary>
    public const int RankHasCover = 0;
    /// <summary>Pořadí pro řazení: zatím nevíme (obálka se možná najde v externím zdroji).</summary>
    public const int RankUnknown = 1;
    /// <summary>Pořadí pro řazení: víme, že obálka chybí.</summary>
    public const int RankMissing = 2;

    private readonly ConcurrentDictionary<string, bool> _known = new(StringComparer.OrdinalIgnoreCase);

    public void MarkFound(string ean) => _known[ean] = true;
    public void MarkMissing(string ean) => _known[ean] = false;
    public void Forget(string ean) => _known.TryRemove(ean, out _);

    /// <summary>Nižší číslo = dřív ve výsledcích.</summary>
    public int Rank(string? ean, string? imageUrl)
    {
        if (!string.IsNullOrEmpty(ean) && _known.TryGetValue(ean, out var found))
            return found ? RankHasCover : RankMissing;
        if (string.IsNullOrWhiteSpace(ean)) return RankMissing; // bez EAN appka obálku vůbec nenačte
        return HasUsableImageUrl(imageUrl) ? RankHasCover : RankUnknown;
    }

    /// <summary>Stejná pravidla jako pool seznamky (<see cref="DatingCacheService"/>).</summary>
    public static bool HasUsableImageUrl(string? imageUrl) =>
        !string.IsNullOrWhiteSpace(imageUrl)
        && !imageUrl.Contains(".gif", StringComparison.OrdinalIgnoreCase)
        && !imageUrl.Contains("ArticleCoversOld", StringComparison.Ordinal);

    /// <summary>Naplní evidenci z názvů souborů v adresáři cache obálek (jeden průchod adresářem).</summary>
    public int SeedFromDirectory(string directory, CancellationToken ct = default)
    {
        if (!Directory.Exists(directory)) return 0;
        var count = 0;
        foreach (var path in Directory.EnumerateFiles(directory))
        {
            ct.ThrowIfCancellationRequested();
            var ext = Path.GetExtension(path);
            var ean = Path.GetFileNameWithoutExtension(path);
            if (ext.Equals(".jpg", StringComparison.OrdinalIgnoreCase))
                _known[ean] = true; // .jpg má přednost před případným starým .notfound
            else if (ext.Equals(".notfound", StringComparison.OrdinalIgnoreCase))
                _known.TryAdd(ean, false);
            else
                continue;
            count++;
        }
        return count;
    }
}

/// <summary>Jednorázové naplnění <see cref="CoverAvailability"/> po startu, mimo cestu požadavků.</summary>
public sealed class CoverAvailabilitySeeder(CoverAvailability covers, ILogger<CoverAvailabilitySeeder> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Yield();
        try
        {
            var dir = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "covers");
            var n = covers.SeedFromDirectory(dir, stoppingToken);
            logger.LogInformation("Evidence obálek naplněna: {Count} souborů", n);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            // Bez evidence hledání funguje dál, jen řadí podle ImageUrl z databáze.
            logger.LogWarning(ex, "Evidenci obálek se nepodařilo naplnit");
        }
    }
}
