using System.Globalization;
using System.Text;
using CtuApp.Backend.Models;

namespace CtuApp.Backend.Services;

/// <summary>Jedna kniha, ze které se skládá profil chuti, a její váha (Přečteno 3, Právě čtu 2, Chci číst 1, stárne; odmítnutá −1).</summary>
public sealed record TasteSignal(BookDto Book, double Weight);

/// <summary>Profil chuti uživatele. Autoři a série se párují podle ID / názvu, slova podle zkráceného základu.</summary>
public sealed class TasteProfile
{
    public Dictionary<int, double> Authors { get; } = new();
    public Dictionary<string, double> Series { get; } = new();
    public Dictionary<string, double> Publishers { get; } = new();
    /// <summary>Vektor slov z popisů knih, které uživatel chce / čte / přečetl (bez odmítnutých).</summary>
    public Dictionary<string, double> Words { get; } = new();
    /// <summary>Kolik knih (bez odmítnutých) profil tvoří.</summary>
    public int PositiveBooks { get; set; }
}

/// <summary>
/// Jednoduché doporučování do Knižní seznamky bez AI: skóre podle autorů, sérií, nakladatele a slov z popisu knih
/// z poličky. Odmítnuté knihy (swipe doleva) snižují skóre jejich autora a série. Čistá logika bez DB, jde snadno testovat.
/// </summary>
public static class DatingRecommender
{
    // Váhy složek skóre. Síla každé složky je v rozmezí −1…1 (jedna přečtená kniha autora = plná síla).
    public const double AuthorWeight = 5;
    public const double SeriesWeight = 4;
    public const double PublisherWeight = 1;
    public const double DescriptionWeight = 3;

    public const int BatchTotal = 50;
    public const int PersonalizedCount = 30;
    public const int RecentCount = 10;
    /// <summary>Pod tímto počtem knih v poličce se nedoporučuje (jako dřív: novinky + náhoda).</summary>
    public const int MinShelfBooks = 3;
    public const int ColdStartRecent = 15;

    public const double WeightWantToRead = 1;
    public const double WeightReading = 2;
    public const double WeightRead = 3;
    public const double WeightSkipped = -1;

    public static double WeightForStatus(string? status) => status switch
    {
        nameof(BookStatus.Precteno) => WeightRead,
        nameof(BookStatus.PraveCtu) => WeightReading,
        _ => WeightWantToRead,
    };

    /// <summary>Za jak dlouho ztratí kniha z poličky polovinu váhy v profilu chuti.</summary>
    public const double HalfLifeDays = 180;
    /// <summary>Spodní mez stárnutí, aby staré oblíbené knihy z profilu úplně nezmizely.</summary>
    public const double MinDecay = 0.25;

    /// <summary>Koeficient stárnutí 0,25…1 podle stáří knihy (datum dočtení, začátku čtení nebo přidání).</summary>
    public static double Decay(DateTime since, DateTime now) =>
        Math.Max(MinDecay, Math.Pow(0.5, Math.Max(0, (now - since).TotalDays) / HalfLifeDays));

    private static readonly HashSet<string> StopWords = new(StringComparer.Ordinal)
    {
        "ktery", "ktera", "ktere", "kteri", "ktereho", "ktery", "ktere", "kterou", "jejich", "jeho", "jeji",
        "tento", "tato", "toto", "tyto", "jako", "nebo", "kdyz", "protoze", "ktere", "take", "jsou", "byla",
        "byli", "bylo", "bude", "ktery", "vsak", "ale", "pres", "pred", "pod", "nad", "knih", "kniha", "knize",
        "knihy", "pribeh", "pribehu", "autor", "autorka", "autora", "ctenar", "ctenare", "prvni", "dalsi",
        "novy", "nova", "nove", "svuj", "sve", "svou", "svem", "sebe", "jeste", "jiz", "jen", "pouze", "vice",
        "nejen", "tedy", "ovsem", "behem", "potom", "pote", "kdyz", "nikdy", "vzdy", "kazdy", "kazda",
    };

    /// <summary>Slova popisu: malá písmena, bez diakritiky, min. 4 písmena, bez stop slov, zkrácená na 5 znaků (hrubý stemming češtiny).</summary>
    public static HashSet<string> Tokenize(string? text)
    {
        var result = new HashSet<string>(StringComparer.Ordinal);
        if (string.IsNullOrWhiteSpace(text)) return result;

        var sb = new StringBuilder(8);
        void Flush()
        {
            if (sb.Length >= 4)
            {
                var w = sb.ToString();
                if (!StopWords.Contains(w)) result.Add(w.Length > 5 ? w[..5] : w);
            }
            sb.Clear();
        }

        foreach (var ch in text.Normalize(NormalizationForm.FormD))
        {
            var cat = CharUnicodeInfo.GetUnicodeCategory(ch);
            if (cat == UnicodeCategory.NonSpacingMark) continue;
            if (char.IsLetter(ch)) sb.Append(char.ToLowerInvariant(ch));
            else Flush();
        }
        Flush();
        return result;
    }

    // Tokeny popisu se počítají jednou na knihu (objekty žijí v paměťové cache 12 h), ne při každém requestu.
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<BookDto, HashSet<string>> TokenCache = new();

    private static HashSet<string> TokensOf(BookDto b) => TokenCache.GetValue(b, x => Tokenize(x.Description));

    private static string NormKey(string? s) => s?.Trim().ToLowerInvariant() ?? "";

    public static TasteProfile BuildProfile(IEnumerable<TasteSignal> signals)
    {
        var p = new TasteProfile();
        foreach (var (book, weight) in signals)
        {
            if (weight == 0) continue;
            foreach (var a in book.Authors) Add(p.Authors, a.Id, weight);
            var series = NormKey(book.Series);
            if (series.Length > 0) Add(p.Series, series, weight);

            if (weight < 0) continue; // odmítnutí neříká nic o nakladateli ani tématu
            p.PositiveBooks++;
            var pub = NormKey(book.Publisher);
            if (pub.Length > 0) Add(p.Publishers, pub, weight);
            foreach (var w in Tokenize(book.Description)) Add(p.Words, w, weight);
        }
        return p;
    }

    private static void Add<TKey>(Dictionary<TKey, double> d, TKey key, double w) where TKey : notnull =>
        d[key] = d.GetValueOrDefault(key) + w;

    /// <summary>Síla shody −1…1: 1 = jedna přečtená kniha (váha 3) nebo víc, −1 = odmítnutá.</summary>
    private static double Strength(double w) => Math.Clamp(w / WeightRead, -1, 1);

    /// <summary>Inverzní četnost slov spočtená nad kandidáty (běžná slova váží méně než vzácná).</summary>
    public static Dictionary<string, double> BuildIdf(IReadOnlyList<HashSet<string>> candidateTokens)
    {
        var df = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var tokens in candidateTokens)
            foreach (var t in tokens)
                df[t] = df.GetValueOrDefault(t) + 1;
        var n = Math.Max(1, candidateTokens.Count);
        return df.ToDictionary(kv => kv.Key, kv => Math.Log(1 + (double)n / kv.Value), StringComparer.Ordinal);
    }

    /// <summary>Skóre jedné knihy. Může být záporné (autor či série, které uživatel odmítl).</summary>
    public static double Score(TasteProfile profile, BookDto book, HashSet<string> tokens, IReadOnlyDictionary<string, double> idf)
    {
        double score = 0;

        if (book.Authors.Count > 0)
        {
            var best = 0.0;
            var worst = 0.0;
            foreach (var a in book.Authors)
            {
                if (!profile.Authors.TryGetValue(a.Id, out var w)) continue;
                var s = Strength(w);
                if (s > best) best = s;
                if (s < worst) worst = s;
            }
            score += AuthorWeight * (best > 0 ? best : worst);
        }

        var series = NormKey(book.Series);
        if (series.Length > 0 && profile.Series.TryGetValue(series, out var sw))
            score += SeriesWeight * Strength(sw);

        var pub = NormKey(book.Publisher);
        if (pub.Length > 0 && profile.Publishers.TryGetValue(pub, out var pw))
            score += PublisherWeight * Math.Clamp(pw / (2 * WeightRead), 0, 1);

        score += DescriptionWeight * DescriptionSimilarity(profile, tokens, idf);
        return score;
    }

    /// <summary>Kosinová podobnost (TF-IDF) popisu knihy a profilu slov, 0…1.</summary>
    private static double DescriptionSimilarity(TasteProfile profile, HashSet<string> tokens, IReadOnlyDictionary<string, double> idf)
    {
        if (tokens.Count == 0 || profile.Words.Count == 0) return 0;
        double dot = 0, bookNorm = 0;
        foreach (var t in tokens)
        {
            var i = idf.GetValueOrDefault(t, 1);
            bookNorm += i * i;
            if (profile.Words.TryGetValue(t, out var w)) dot += w * i * i;
        }
        if (dot == 0) return 0;
        double profNorm = 0;
        foreach (var (t, w) in profile.Words)
        {
            var i = idf.GetValueOrDefault(t, 1);
            profNorm += (w * i) * (w * i);
        }
        return dot / (Math.Sqrt(bookNorm) * Math.Sqrt(profNorm));
    }

    /// <summary>
    /// Sestaví nabídku 50 knih: až 30 podle skóre (vážený los z kladně hodnocených, ať se nabídka neopakuje),
    /// 10 novinek a zbytek náhodně. Při prázdné či malé poličce vrací staré chování (15 novinek + náhoda).
    /// Knihy v <paramref name="excludedIds"/> (polička, odmítnuté) se nikdy nenabídnou.
    /// </summary>
    public static List<BookDto> Select(
        IReadOnlyList<BookDto> pool,
        IReadOnlyList<BookDto> recent,
        TasteProfile profile,
        ISet<int> excludedIds,
        Random rnd)
    {
        var taken = new HashSet<int>(excludedIds);
        var result = new List<BookDto>(BatchTotal);

        bool TryAdd(BookDto b)
        {
            if (result.Count >= BatchTotal || !taken.Add(b.Id)) return false;
            result.Add(b);
            return true;
        }

        var personalize = profile.PositiveBooks >= MinShelfBooks;
        if (personalize)
        {
            // Kandidáti: pool + novinky bez duplicit a bez vyloučených.
            var candidates = pool.Concat(recent).Where(b => !excludedIds.Contains(b.Id)).DistinctBy(b => b.Id).ToList();
            var tokens = candidates.Select(TokensOf).ToList();
            var idf = BuildIdf(tokens);

            var scored = new List<(BookDto Book, double Score)>();
            for (var i = 0; i < candidates.Count; i++)
            {
                var s = Score(profile, candidates[i], tokens[i], idf);
                if (s > 0) scored.Add((candidates[i], s));
            }

            // Efraimidis–Spirakis: vážený los bez vracení, klíč = u^(1/skóre).
            var drawn = scored
                .Select(x => (x.Book, Key: Math.Pow(rnd.NextDouble(), 1.0 / x.Score)))
                .OrderByDescending(x => x.Key)
                .Take(PersonalizedCount);
            foreach (var (book, _) in drawn) TryAdd(book);
        }

        var recentTarget = personalize ? result.Count + RecentCount : ColdStartRecent;
        foreach (var b in recent.OrderBy(_ => rnd.Next()))
        {
            if (result.Count >= recentTarget) break;
            TryAdd(b);
        }

        var attempts = 0;
        while (result.Count < BatchTotal && attempts < 500 && pool.Count > 0)
        {
            attempts++;
            TryAdd(pool[rnd.Next(pool.Count)]);
        }

        return result.OrderBy(_ => rnd.Next()).ToList();
    }
}
