using CtuApp.Models;
using Microsoft.Maui.Storage;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace CtuApp.Services
{
    public class BookApiService
    {
        private const string ApiKeySlotName = "google_books_api_key";
        private const string MyActualApiKey = "AIzaSyDV3frxLF-HM7z2VPZvwRYUqclUeVcb2b4";

        private static readonly HttpClient _httpClient = new HttpClient();

        private static readonly HashSet<string> CzechPublishers = new(StringComparer.OrdinalIgnoreCase)
        {
            "albatros", "egmont", "euromedia", "ikar", "nakladatelstvi", "nakladatelství", "host", "argo", "cpress", "fragment", "xyz"
        };

        private static readonly HashSet<string> EditionNoiseWords = new(StringComparer.OrdinalIgnoreCase)
        {
            "vydani", "vydání", "edition", "edice", "paperback", "hardcover", "brozovane", "brožované", "ilustrovane", "ilustrované", "dotisk", "reprint", "komplet"
        };

        private static readonly string[] CzechTitleHints =
        {
            " kámen ", " mudrc", " tajemn", " komnat", " vězeň", " vezen", " azkab", " ohniv", " pohár", " pohar ",
            " fénix", " fenix", " princ ", " krve", " relikvi", " smrti", " díl ", " dil ", " část ", " cast "
        };

        private static readonly string[] ForeignTitleMarkers =
        {
            " und ", " der ", " die ", " das ", " des ", " ein ", " eine ",
            " and ", " the ", " of ", " order ", " deathly ", " hallows "
        };

        private static readonly string[] CompanionNoiseMarkers =
        {
            " encykloped", " historie ", " fenomen ", " svet ", " kontinent ", " rpg ",
            " komiks ", " manga ", " pruvodce ", " guide ", " world ", " artbook ",
            " ilustrovany ", " omalovank", " coloring "
        };

        private static readonly string[] SeriesPackagingNoiseMarkers =
        {
            " boxed set ", " box set ", " complete collection ", " collection ",
            " omnibus ", " complete edition ", " illustrated edition ", " illustrated ",
            " collector s edition ", " books set ", " set the ", " stories boxed set ",
            " komplet ", " kolekce ", " sada "
        };

        public async Task SaveApiKeyAsync(string key) =>
            await SecureStorage.Default.SetAsync(ApiKeySlotName, key);

        public async Task<string> GetApiKeyAsync()
        {
            var key = await SecureStorage.Default.GetAsync(ApiKeySlotName);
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
            string clean = (query ?? string.Empty).Trim();

            if (string.IsNullOrWhiteSpace(clean))
            {
                return new List<BookItem>();
            }

            string intitleQuery = BuildIntitleQuery(clean);
            string plainQuery = Uri.EscapeDataString(clean);

            var urls = new[]
            {
                $"https://www.googleapis.com/books/v1/volumes?q={intitleQuery}&langRestrict=cs&printType=books&maxResults=40&startIndex=0&key={key}",
                $"https://www.googleapis.com/books/v1/volumes?q={intitleQuery}&langRestrict=cs&printType=books&maxResults=40&startIndex=40&key={key}",
                $"https://www.googleapis.com/books/v1/volumes?q={intitleQuery}&printType=books&maxResults=40&startIndex=0&key={key}",
                $"https://www.googleapis.com/books/v1/volumes?q={plainQuery}&langRestrict=cs&printType=books&maxResults=20&startIndex=0&key={key}"
            };

            var fetchTasks = urls.Select(FetchRawAsync).ToArray();
            await Task.WhenAll(fetchTasks);

            var raw = fetchTasks
                .SelectMany(t => t.Result)
                .Where(b => b?.VolumeInfo != null)
                .ToList();

            var queryWords = GetQueryWords(clean);
            if (queryWords.Count == 0)
            {
                return new List<BookItem>();
            }

            var normalizedQuery = NormalizeForDedup(clean);
            var seriesKey = DetectSeriesKey(normalizedQuery);
            var deduped = FilterRankAndDedup(raw, queryWords, normalizedQuery, relaxedLanguage: false, seriesKey);

            // If strict pass is too small, run controlled series fallback for known noisy franchises.
            if (deduped.Count < 5)
            {
                var fallbackTerms = BuildFallbackSeriesQueries(clean);
                if (fallbackTerms.Count > 0)
                {
                    var fallbackUrls = fallbackTerms
                        .SelectMany(term => BuildFallbackUrlsForTerm(term, key))
                        .Distinct(StringComparer.Ordinal)
                        .ToArray();

                    var fallbackTasks = fallbackUrls.Select(FetchRawAsync).ToArray();
                    await Task.WhenAll(fallbackTasks);

                    var fallbackRaw = fallbackTasks
                        .SelectMany(t => t.Result)
                        .Where(b => b?.VolumeInfo != null)
                        .ToList();

                    var mergedRaw = raw.Concat(fallbackRaw).ToList();
                    var relaxed = FilterRankAndDedup(mergedRaw, queryWords, normalizedQuery, relaxedLanguage: true, seriesKey);

                    if (relaxed.Count > deduped.Count)
                    {
                        deduped = relaxed;
                    }
                }
            }

            deduped = ApplySeriesLanguageBalance(deduped, seriesKey);

            foreach (var book in deduped)
            {
                EnrichCoverUrl(book);
            }

            return deduped;
        }

        private static List<BookItem> FilterRankAndDedup(
            List<BookItem> raw,
            List<string> queryWords,
            string normalizedQuery,
            bool relaxedLanguage,
            string? seriesKey)
        {
            var paddedNormalizedQuery = $" {normalizedQuery} ";

            var candidates = raw
                .Select(b =>
                {
                    var normalizedTitle = NormalizeForDedup(b.VolumeInfo?.Title);
                    var paddedNormalizedTitle = $" {normalizedTitle} ";
                    var ratio = GetTitleMatchRatio(b.VolumeInfo?.Title, queryWords);
                    var isCompanionNoise = IsCompanionNoise(paddedNormalizedTitle, paddedNormalizedQuery);
                    var score = ComputeRelevanceScore(b, ratio, normalizedQuery, isCompanionNoise);
                    var isSeriesCore = IsSeriesCoreBook(b, seriesKey);
                    var isSeriesPackagingNoise = IsSeriesPackagingNoise(paddedNormalizedTitle, seriesKey);
                    return new
                    {
                        Book = b,
                        MatchRatio = ratio,
                        Score = score,
                        IsCompanionNoise = isCompanionNoise,
                        IsSeriesCore = isSeriesCore,
                        IsSeriesPackagingNoise = isSeriesPackagingNoise
                    };
                })
                .Where(x => x.MatchRatio >= 0.34 || (!string.IsNullOrEmpty(seriesKey) && relaxedLanguage && x.IsSeriesCore))
                .Where(x => relaxedLanguage
                    ? IsLikelyCzechOrLocalizedRelaxed(x.Book, x.MatchRatio, seriesKey, x.IsSeriesCore)
                    : IsLikelyCzechOrLocalized(x.Book, x.MatchRatio))
                .Where(x => !x.IsCompanionNoise)
                .Where(x => string.IsNullOrEmpty(seriesKey) || x.IsSeriesCore)
                .Where(x => !x.IsSeriesPackagingNoise)
                .Where(x => x.Book.VolumeInfo.PageCount == 0 || x.Book.VolumeInfo.PageCount > 5)
                .Where(x => HasAnyCoverSource(x.Book))
                .OrderByDescending(x => x.Score)
                .ThenByDescending(x => x.Book.VolumeInfo.PageCount)
                .Select(x => x.Book)
                .ToList();

            var deduped = DeduplicateBooks(candidates);
            return deduped.Take(20).ToList();
        }

        private static string? DetectSeriesKey(string normalizedQuery)
        {
            if (normalizedQuery.Contains("harry potter", StringComparison.Ordinal))
            {
                return "harry_potter";
            }

            if (normalizedQuery.Contains("zaklinac", StringComparison.Ordinal) || normalizedQuery.Contains("witcher", StringComparison.Ordinal))
            {
                return "witcher";
            }

            return null;
        }

        private static List<string> BuildFallbackSeriesQueries(string query)
        {
            string nq = NormalizeForDedup(query);

            if (nq.Contains("harry potter", StringComparison.Ordinal))
            {
                return new List<string>
                {
                    "harry potter a kamen mudrcu",
                    "harry potter a tajemna komnata",
                    "harry potter a vezen z azkabanu",
                    "harry potter a ohnivy pohar",
                    "harry potter a fenixuv rad",
                    "harry potter a princ dvoji krve",
                    "harry potter a relikvie smrti"
                };
            }

            if (nq.Contains("zaklinac", StringComparison.Ordinal) || nq.Contains("witcher", StringComparison.Ordinal))
            {
                return new List<string>
                {
                    "zaklinac sapkowski",
                    "zaklinac posledni prani",
                    "zaklinac mec osudu",
                    "zaklinac krev elfu",
                    "zaklinac cas opovrzeni",
                    "zaklinac krest ohnem",
                    "zaklinac vez lastovky",
                    "zaklinac pani jezera",
                    "witcher last wish",
                    "witcher sword of destiny"
                };
            }

            return new List<string>();
        }

        private static IEnumerable<string> BuildFallbackUrlsForTerm(string term, string key)
        {
            string intitle = BuildIntitleQuery(term);
            string plain = Uri.EscapeDataString(term);

            yield return $"https://www.googleapis.com/books/v1/volumes?q={intitle}&langRestrict=cs&printType=books&maxResults=20&startIndex=0&key={key}";
            yield return $"https://www.googleapis.com/books/v1/volumes?q={intitle}&langRestrict=sk&printType=books&maxResults=20&startIndex=0&key={key}";
            yield return $"https://www.googleapis.com/books/v1/volumes?q={plain}&langRestrict=cs&printType=books&maxResults=20&startIndex=0&key={key}";
            yield return $"https://www.googleapis.com/books/v1/volumes?q={plain}&langRestrict=sk&printType=books&maxResults=20&startIndex=0&key={key}";
        }

        private static string BuildIntitleQuery(string clean)
        {
            var words = clean
                .Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Where(w => w.Length >= 1)
                .Select(Uri.EscapeDataString)
                .ToList();

            if (words.Count == 0)
            {
                return Uri.EscapeDataString(clean);
            }

            return string.Join("+", words.Select(w => $"intitle:{w}"));
        }

        private static async Task<List<BookItem>> FetchRawAsync(string url)
        {
            try
            {
                var response = await _httpClient.GetAsync(url);
                if (!response.IsSuccessStatusCode)
                {
                    return new List<BookItem>();
                }

                string json = await response.Content.ReadAsStringAsync();
                var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
                var root = JsonSerializer.Deserialize<GoogleBooksRoot>(json, options);
                return root?.Items ?? new List<BookItem>();
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[BookApiService] FetchRaw error: {ex.Message}");
                return new List<BookItem>();
            }
        }

        private static List<string> GetQueryWords(string query)
        {
            return NormalizeForDedup(query)
                .Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Where(w => w.Length >= 2)
                .ToList();
        }

        private static double GetTitleMatchRatio(string? title, List<string> queryWords)
        {
            if (string.IsNullOrWhiteSpace(title) || queryWords.Count == 0)
            {
                return 0;
            }

            string normalizedTitle = NormalizeForDedup(title);
            int matched = queryWords.Count(w => normalizedTitle.Contains(w, StringComparison.Ordinal));
            return (double)matched / queryWords.Count;
        }

        private static int ComputeRelevanceScore(BookItem book, double titleMatchRatio, string normalizedQuery, bool isCompanionNoise)
        {
            int score = 0;
            var info = book.VolumeInfo;

            score += (int)Math.Round(titleMatchRatio * 100);

            var normalizedTitle = NormalizeForDedup(info.Title);
            var paddedTitle = $" {normalizedTitle} ";
            var paddedQuery = $" {normalizedQuery} ";

            if (!string.IsNullOrWhiteSpace(normalizedQuery) && !string.IsNullOrWhiteSpace(normalizedTitle))
            {
                if (normalizedTitle.Equals(normalizedQuery, StringComparison.Ordinal)) score += 35;
                else if (normalizedTitle.StartsWith(normalizedQuery, StringComparison.Ordinal)) score += 18;
                else if (paddedTitle.Contains(paddedQuery, StringComparison.Ordinal)) score += 12;
            }

            var lang = (info.Language ?? string.Empty).Trim().ToLowerInvariant();
            if (lang == "cs") score += 30;
            else if (string.IsNullOrEmpty(lang)) score += 15;
            else if (titleMatchRatio >= 0.8) score += 8;

            if (HasCzechPublisher(book)) score += 12;
            if (HasIsbn13(book)) score += 12;
            else if (HasIsbn10(book)) score += 6;

            if (info.PageCount > 100) score += 6;
            else if (info.PageCount > 10) score += 2;

            if (info.ImageLinks?.Thumbnail != null) score += 6;
            if (HasAnyCoverSource(book) && info.ImageLinks?.Thumbnail == null) score += 3;

            if (isCompanionNoise) score -= 50;

            return score;
        }

        private static bool IsLikelyCzechOrLocalized(BookItem book, double matchRatio)
        {
            var info = book.VolumeInfo;
            var lang = (info.Language ?? string.Empty).Trim().ToLowerInvariant();
            var titleNorm = $" {NormalizeForDedup(info.Title)} ";

            if (lang == "cs")
            {
                return true;
            }

            if (HasCzechPublisher(book))
            {
                return true;
            }

            bool hasCzechTextSignal = HasStrongCzechTextSignal(titleNorm);
            bool hasForeignMarkers = HasForeignTextSignal(titleNorm);

            if (string.IsNullOrEmpty(lang))
            {
                return matchRatio >= 0.7 && (hasCzechTextSignal || HasCzechPublisher(book));
            }

            if (hasForeignMarkers && !hasCzechTextSignal)
            {
                return false;
            }

            if (hasCzechTextSignal && matchRatio >= 0.7)
            {
                return true;
            }

            return false;
        }

        private static bool IsLikelyCzechOrLocalizedRelaxed(BookItem book, double matchRatio, string? seriesKey, bool isSeriesCore)
        {
            if (IsLikelyCzechOrLocalized(book, matchRatio))
            {
                return true;
            }

            var info = book.VolumeInfo;
            var lang = (info.Language ?? string.Empty).Trim().ToLowerInvariant();
            var titleNorm = $" {NormalizeForDedup(info.Title)} ";

            if (HasForeignTextSignal(titleNorm) && !( !string.IsNullOrEmpty(seriesKey) && isSeriesCore))
            {
                return false;
            }

            // Relaxed pass allows SK/EN/PL when match is very strong and it's likely a core book.
            if (lang is "sk" or "en" or "pl")
            {
                bool hasPages = info.PageCount == 0 || info.PageCount > 40;
                if (!string.IsNullOrEmpty(seriesKey))
                {
                    return isSeriesCore && hasPages;
                }
                return matchRatio >= 0.8 && hasPages;
            }

            return false;
        }

        private static bool IsSeriesCoreBook(BookItem book, string? seriesKey)
        {
            if (string.IsNullOrEmpty(seriesKey))
            {
                return true;
            }

            string title = NormalizeForDedup(book.VolumeInfo?.Title);

            if (seriesKey == "harry_potter")
            {
                if (!title.Contains("harry potter", StringComparison.Ordinal))
                {
                    return false;
                }

                if (title.Equals("harry potter", StringComparison.Ordinal))
                {
                    return true;
                }

                string[] hpCoreMarkers =
                {
                    "kamen mudrc", "tajemna komnata", "vezen z azkabanu", "ohnivy pohar",
                    "fenixuv rad", "princ dvoji krve", "relikvie smrti",
                    "philosopher s stone", "sorcerer s stone", "chamber of secrets",
                    "prisoner of azkaban", "goblet of fire", "order of the phoenix",
                    "half blood prince", "deathly hallows"
                };

                string[] hpNoise =
                {
                    "critical", "perspective", "analysis", "encycloped", "guide",
                    "felsefe", "tasi", "magie", "theory",
                    "slytherin", "ravenclaw", "hufflepuff", "gryffindor"
                };

                if (hpNoise.Any(n => title.Contains(n, StringComparison.Ordinal)))
                {
                    return false;
                }

                return hpCoreMarkers.Any(m => title.Contains(m, StringComparison.Ordinal));
            }

            if (seriesKey == "witcher")
            {
                string[] witcherCoreMarkers =
                {
                    "posledni prani", "mec osudu", "krev elfu", "cas opovrzeni", "krest ohnem",
                    "vez lastovky", "pani jezera", "sezona bouri",
                    "last wish", "sword of destiny", "blood of elves", "time of contempt",
                    "baptism of fire", "tower of the swallow", "lady of the lake", "season of storms"
                };

                if (witcherCoreMarkers.Any(m => title.Contains(m, StringComparison.Ordinal)))
                {
                    return true;
                }

                bool hasRoot = title.Contains("zaklinac", StringComparison.Ordinal) || title.Contains("witcher", StringComparison.Ordinal);
                if (!hasRoot)
                {
                    return false;
                }

                if (title.Equals("zaklinac", StringComparison.Ordinal) || title.Equals("the witcher", StringComparison.Ordinal))
                {
                    return true;
                }

                return false;
            }

            return true;
        }

        private static List<BookItem> ApplySeriesLanguageBalance(List<BookItem> books, string? seriesKey)
        {
            if (string.IsNullOrEmpty(seriesKey) || books.Count == 0)
            {
                return books;
            }

            var preferred = books
                .Where(b =>
                {
                    var lang = (b.VolumeInfo?.Language ?? string.Empty).Trim().ToLowerInvariant();
                    return lang == "cs" || lang == "sk";
                })
                .ToList();

            var others = books
                .Where(b =>
                {
                    var lang = (b.VolumeInfo?.Language ?? string.Empty).Trim().ToLowerInvariant();
                    return lang != "cs" && lang != "sk";
                })
                .ToList();

            // For known series queries, if we have any CZ/SK results, keep only those.
            // This avoids flooding the list with EN variants when local editions exist.
            if (preferred.Count > 0)
            {
                return preferred.Take(12).ToList();
            }

            return preferred
                .Concat(others.Take(12 - preferred.Count))
                .Take(12)
                .ToList();
        }

        private static bool IsSeriesPackagingNoise(string paddedNormalizedTitle, string? seriesKey)
        {
            if (string.IsNullOrEmpty(seriesKey))
            {
                return false;
            }

            return SeriesPackagingNoiseMarkers.Any(m => paddedNormalizedTitle.Contains(m, StringComparison.Ordinal));
        }

        private static bool HasStrongCzechTextSignal(string normalizedTitle)
        {
            return CzechTitleHints.Any(h => normalizedTitle.Contains(h, StringComparison.Ordinal));
        }

        private static bool HasForeignTextSignal(string normalizedTitle)
        {
            return ForeignTitleMarkers.Any(h => normalizedTitle.Contains(h, StringComparison.Ordinal));
        }

        private static bool IsCompanionNoise(string paddedNormalizedTitle, string paddedNormalizedQuery)
        {
            if (string.IsNullOrWhiteSpace(paddedNormalizedTitle))
            {
                return false;
            }

            if (QueryRequestsCompanionContent(paddedNormalizedQuery))
            {
                return false;
            }

            return CompanionNoiseMarkers.Any(m => paddedNormalizedTitle.Contains(m, StringComparison.Ordinal));
        }

        private static bool QueryRequestsCompanionContent(string paddedNormalizedQuery)
        {
            return CompanionNoiseMarkers.Any(m => paddedNormalizedQuery.Contains(m, StringComparison.Ordinal));
        }

        private static List<BookItem> DeduplicateBooks(List<BookItem> books)
        {
            var byWork = books
                .GroupBy(CreateSeriesAwareDedupKey)
                .Select(g => SelectBestEdition(g.ToList()))
                .ToList();

            var mergedLoose = byWork
                .GroupBy(CreateLooseSeriesKey)
                .SelectMany(g =>
                {
                    if (ShouldMergeLooseGroup(g))
                    {
                        return Enumerable.Repeat(SelectBestEdition(g.ToList()), 1);
                    }

                    return g.AsEnumerable();
                })
                .OrderByDescending(b => HasCzechPublisher(b) ? 1 : 0)
                .ThenByDescending(b => HasIsbn13(b) ? 1 : 0)
                .ThenByDescending(b => b.VolumeInfo.PageCount)
                .ToList();

            return mergedLoose;
        }

        private static string CreateSeriesAwareDedupKey(BookItem book)
        {
            var title = NormalizeForDedup(book.VolumeInfo?.Title);
            var author = GetAuthorDedupToken(book);

            string volumeToken = ExtractVolumeToken(title);
            string titleCore = BuildTitleCore(title);

            return $"{titleCore}|{author}|{volumeToken}";
        }

        private static string CreateLooseSeriesKey(BookItem book)
        {
            var title = NormalizeForDedup(book.VolumeInfo?.Title);
            string volumeToken = ExtractVolumeToken(title);
            string titleCore = BuildTitleCore(title);
            return $"{titleCore}|{volumeToken}";
        }

        private static bool ShouldMergeLooseGroup(IGrouping<string, BookItem> group)
        {
            if (group.Count() <= 1)
            {
                return false;
            }

            var titleCores = group
                .Select(b => BuildTitleCore(NormalizeForDedup(b.VolumeInfo?.Title)))
                .Distinct(StringComparer.Ordinal)
                .ToList();

            if (titleCores.Count != 1)
            {
                return false;
            }

            var words = titleCores[0]
                .Split(' ', StringSplitOptions.RemoveEmptyEntries);

            bool shortGenericTitle = words.Length <= 2;

            bool anyMissingAuthor = group.Any(b => string.IsNullOrWhiteSpace(GetAuthorDedupToken(b)));
            bool allSameAuthor = group
                .Select(GetAuthorDedupToken)
                .Distinct(StringComparer.Ordinal)
                .Count() <= 1;

            return shortGenericTitle && (anyMissingAuthor || allSameAuthor);
        }

        private static string GetAuthorDedupToken(BookItem book)
        {
            var authors = book.VolumeInfo?.Authors;
            if (authors == null || authors.Count == 0)
            {
                return string.Empty;
            }

            var normalized = authors
                .Select(NormalizeForDedup)
                .Where(a => !string.IsNullOrWhiteSpace(a))
                .OrderBy(a => a, StringComparer.Ordinal)
                .ToList();

            return normalized.Count > 0 ? normalized[0] : string.Empty;
        }

        private static string BuildTitleCore(string normalizedTitle)
        {
            if (string.IsNullOrWhiteSpace(normalizedTitle))
            {
                return string.Empty;
            }

            var words = normalizedTitle
                .Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Where(w => !EditionNoiseWords.Contains(w))
                .Where(w => !Regex.IsMatch(w, "^(19|20)\\d{2}$"))
                .ToList();

            if (words.Count == 0)
            {
                return normalizedTitle;
            }

            return string.Join(" ", words);
        }

        private static string ExtractVolumeToken(string normalizedTitle)
        {
            if (string.IsNullOrWhiteSpace(normalizedTitle))
            {
                return string.Empty;
            }

            var explicitVolume = Regex.Match(
                normalizedTitle,
                @"\b(?:dil|díl|cast|část|kniha|book|volume|vol)\s*(\d+|[ivxlcdm]+)\b",
                RegexOptions.IgnoreCase);

            if (explicitVolume.Success)
            {
                return explicitVolume.Groups[1].Value;
            }

            var shortNumeric = Regex.Matches(normalizedTitle, @"\b(\d{1,2})\b")
                .Select(m => m.Groups[1].Value)
                .FirstOrDefault(n => int.TryParse(n, out int value) && value > 0 && value <= 20);

            return shortNumeric ?? string.Empty;
        }

        private static BookItem SelectBestEdition(List<BookItem> editions)
        {
            return editions
                .OrderByDescending(b => HasIsbn13(b) ? 1 : 0)
                .ThenByDescending(b => HasCzechPublisher(b) ? 1 : 0)
                .ThenByDescending(b => b.VolumeInfo?.PageCount ?? 0)
                .ThenByDescending(b => b.VolumeInfo?.ImageLinks?.Thumbnail != null ? 1 : 0)
                .First();
        }

        private static bool HasAnyCoverSource(BookItem b)
        {
            bool hasGoogleThumb = !string.IsNullOrWhiteSpace(b.VolumeInfo?.ImageLinks?.Thumbnail);
            bool hasIsbn = TryGetStableIsbn(b, out _);
            return hasGoogleThumb || hasIsbn;
        }

        private static bool HasIsbn13(BookItem b) =>
            b.VolumeInfo?.IndustryIdentifiers?.Any(i => i.Type == "ISBN_13" && !string.IsNullOrWhiteSpace(i.Identifier)) == true;

        private static bool HasIsbn10(BookItem b) =>
            b.VolumeInfo?.IndustryIdentifiers?.Any(i => i.Type == "ISBN_10" && !string.IsNullOrWhiteSpace(i.Identifier)) == true;

        private static bool TryGetStableIsbn(BookItem b, out string isbn)
        {
            isbn = string.Empty;

            var isbn13 = b.VolumeInfo?.IndustryIdentifiers?
                .FirstOrDefault(i => i.Type == "ISBN_13")?.Identifier;

            var isbn10 = b.VolumeInfo?.IndustryIdentifiers?
                .FirstOrDefault(i => i.Type == "ISBN_10")?.Identifier;

            isbn = NormalizeIsbn(isbn13);
            if (!string.IsNullOrEmpty(isbn))
            {
                return true;
            }

            isbn = NormalizeIsbn(isbn10);
            return !string.IsNullOrEmpty(isbn);
        }

        private static string GetStableIsbnKey(BookItem b)
        {
            return TryGetStableIsbn(b, out var isbn) ? isbn : string.Empty;
        }

        private static bool HasCzechPublisher(BookItem b)
        {
            var publisher = b.VolumeInfo?.Publisher ?? string.Empty;
            return CzechPublishers.Any(cp => publisher.Contains(cp, StringComparison.OrdinalIgnoreCase));
        }

        private static void EnrichCoverUrl(BookItem book)
        {
            if (book?.VolumeInfo == null)
            {
                return;
            }

            book.VolumeInfo.ImageLinks ??= new ImageLinks();

            string? googleThumb = book.VolumeInfo.ImageLinks.Thumbnail?.Replace("http://", "https://");

            string? isbn13 = NormalizeIsbn(book.VolumeInfo.IndustryIdentifiers?
                .FirstOrDefault(i => i.Type == "ISBN_13")?.Identifier);

            string? isbn10 = NormalizeIsbn(book.VolumeInfo.IndustryIdentifiers?
                .FirstOrDefault(i => i.Type == "ISBN_10")?.Identifier);

            if (!string.IsNullOrEmpty(isbn13))
            {
                book.VolumeInfo.ImageLinks.Thumbnail = $"https://covers.openlibrary.org/b/isbn/{isbn13}-L.jpg?default=404";
            }
            else if (!string.IsNullOrEmpty(isbn10))
            {
                book.VolumeInfo.ImageLinks.Thumbnail = $"https://covers.openlibrary.org/b/isbn/{isbn10}-L.jpg?default=404";
            }
            else
            {
                book.VolumeInfo.ImageLinks.Thumbnail = googleThumb;
            }
        }

        private static string NormalizeIsbn(string? isbn)
        {
            if (string.IsNullOrWhiteSpace(isbn))
            {
                return string.Empty;
            }

            var cleaned = Regex.Replace(isbn.ToUpperInvariant(), "[^0-9X]", string.Empty);

            if (cleaned.Length == 10 || cleaned.Length == 13)
            {
                return cleaned;
            }

            return string.Empty;
        }

        private static string NormalizeForDedup(string? input)
        {
            if (string.IsNullOrWhiteSpace(input))
            {
                return string.Empty;
            }

            string s = input.ToLowerInvariant().Normalize(NormalizationForm.FormD);

            s = new string(s.Where(c =>
                CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark).ToArray());

            s = Regex.Replace(s, @"[^a-z0-9\s]", " ");
            s = Regex.Replace(s, @"\s+", " ").Trim();

            return s;
        }
    }
}







