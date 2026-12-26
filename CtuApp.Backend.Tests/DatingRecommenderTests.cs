using CtuApp.Backend.Models;
using CtuApp.Backend.Services;

namespace CtuApp.Backend.Tests;

public class DatingRecommenderTests
{
    private static BookDto B(int id, string? desc = null, int? author = null, string? series = null, string? pub = null) => new()
    {
        Id = id,
        Title = $"Kniha {id}",
        Description = desc,
        Series = series,
        Publisher = pub,
        Authors = author is null ? new() : new() { new AuthorDto { Id = author.Value, Name = $"Autor {author}" } },
    };

    private static (TasteProfile Profile, Dictionary<string, double> Idf) Setup(IEnumerable<TasteSignal> signals, params BookDto[] candidates)
    {
        var profile = DatingRecommender.BuildProfile(signals);
        var idf = DatingRecommender.BuildIdf(candidates.Select(c => DatingRecommender.Tokenize(c.Description)).ToList());
        return (profile, idf);
    }

    private static double Score(TasteProfile p, Dictionary<string, double> idf, BookDto b) =>
        DatingRecommender.Score(p, b, DatingRecommender.Tokenize(b.Description), idf);

    [Fact]
    public void Tokenize_StripsDiacriticsStopWordsAndShortWords()
    {
        var t = DatingRecommender.Tokenize("Detektiv Šimek vyšetřuje vraždu, která byla jako sen.");
        Assert.Contains("detek", t);
        Assert.Contains("simek", t);
        Assert.Contains("vyset", t);
        Assert.DoesNotContain("jako", t);
        Assert.DoesNotContain("byla", t);
        Assert.DoesNotContain("sen", t);
    }

    [Fact]
    public void Tokenize_NullOrEmpty_IsEmpty()
    {
        Assert.Empty(DatingRecommender.Tokenize(null));
        Assert.Empty(DatingRecommender.Tokenize("  "));
    }

    [Theory]
    [InlineData("Precteno", 3)]
    [InlineData("PraveCtu", 2)]
    [InlineData("ChciCist", 1)]
    [InlineData(null, 1)]
    public void WeightForStatus(string? status, double expected) =>
        Assert.Equal(expected, DatingRecommender.WeightForStatus(status));

    [Theory]
    [InlineData(0, 1)]
    [InlineData(180, 0.5)]
    [InlineData(360, 0.25)]
    [InlineData(3000, 0.25)]
    [InlineData(-5, 1)] // datum v budoucnosti (hodiny) nezvyšuje váhu
    public void Decay_HalfLifeWithFloor(int ageDays, double expected)
    {
        var now = new DateTime(2026, 12, 26, 0, 0, 0, DateTimeKind.Utc);
        Assert.Equal(expected, DatingRecommender.Decay(now.AddDays(-ageDays), now), 6);
    }

    [Fact]
    public void SameAuthorAndSeries_ScoresHigherThanUnrelated()
    {
        var read = B(1, "Detektivka z Prahy o vraždě", author: 7, series: "Šimek");
        var related = B(10, "Něco jiného", author: 7, series: "Šimek");
        var unrelated = B(11, "Kuchařka plná receptů");
        var (p, idf) = Setup(new[] { new TasteSignal(read, 3) }, related, unrelated);

        Assert.True(Score(p, idf, related) > 8);
        Assert.Equal(0, Score(p, idf, unrelated));
    }

    [Fact]
    public void WantToRead_IsWeakerThanRead()
    {
        var shelfBook = B(1, author: 7);
        var cand = B(10, author: 7);
        var (pRead, idfR) = Setup(new[] { new TasteSignal(shelfBook, 3) }, cand);
        var (pWant, idfW) = Setup(new[] { new TasteSignal(shelfBook, 1) }, cand);
        Assert.True(Score(pRead, idfR, cand) > Score(pWant, idfW, cand));
    }

    [Fact]
    public void Skipped_LowersAuthorScoreButDoesNotShapeDescriptionProfile()
    {
        var skipped = B(1, "Vampýři a upíři v zámku", author: 7);
        var cand = B(10, "Vampýři a upíři v městě", author: 7);
        var (p, idf) = Setup(new[] { new TasteSignal(skipped, DatingRecommender.WeightSkipped) }, cand);

        Assert.True(Score(p, idf, cand) < 0);
        Assert.Equal(0, p.PositiveBooks);
        Assert.Empty(p.Words);
    }

    [Fact]
    public void DescriptionSimilarity_PrefersSimilarTopic()
    {
        var read = B(1, "Vikingové plují přes moře k pobřeží Anglie");
        var similar = B(10, "Vikingové dobývají pobřeží a moře");
        var other = B(11, "Účetnictví malých firem a daňová přiznání");
        var (p, idf) = Setup(new[] { new TasteSignal(read, 3) }, similar, other);

        Assert.True(Score(p, idf, similar) > Score(p, idf, other));
        Assert.True(Score(p, idf, similar) <= DatingRecommender.DescriptionWeight + 1e-9);
    }

    private static List<BookDto> Pool(int n, Func<int, BookDto>? make = null) =>
        Enumerable.Range(1000, n).Select(i => make?.Invoke(i) ?? B(i, $"Popis {i}")).ToList();

    [Fact]
    public void Select_ColdStart_ReturnsBatchWithoutExcludedOrDuplicates()
    {
        var pool = Pool(200);
        var recent = Pool(20, i => B(i + 5000, "Novinka"));
        var profile = DatingRecommender.BuildProfile(new[] { new TasteSignal(B(1), 3) }); // 1 kniha < 3
        var excluded = new HashSet<int> { 1000, 1001 };

        var result = DatingRecommender.Select(pool, recent, profile, excluded, new Random(1));

        Assert.Equal(DatingRecommender.BatchTotal, result.Count);
        Assert.Equal(result.Count, result.Select(b => b.Id).Distinct().Count());
        Assert.DoesNotContain(result, b => excluded.Contains(b.Id));
        Assert.True(result.Count(b => b.Id >= 5000) >= DatingRecommender.ColdStartRecent);
    }

    [Fact]
    public void Select_Personalized_FavorsRelatedBooksAndKeepsExploration()
    {
        // 40 knih od oblíbeného autora v poolu, zbytek bez vazby.
        var pool = Pool(300, i => i < 1040 ? B(i, "Příběh " + i, author: 7) : B(i, "Jiný popis " + i, author: 100 + i));
        var recent = Pool(20, i => B(i + 5000, "Novinka", author: 9000 + i));
        var shelf = Enumerable.Range(1, 4).Select(i => new TasteSignal(B(i, "Příběh", author: 7), 3));
        var profile = DatingRecommender.BuildProfile(shelf);

        var result = DatingRecommender.Select(pool, recent, profile, new HashSet<int>(), new Random(2));

        Assert.Equal(DatingRecommender.BatchTotal, result.Count);
        Assert.Equal(DatingRecommender.PersonalizedCount, result.Count(b => b.Authors.Any(a => a.Id == 7)));
        Assert.True(result.Count(b => b.Id >= 5000) >= 1 || result.Count(b => b.Authors.All(a => a.Id != 7)) >= 15);
    }

    [Fact]
    public void Select_NeverOffersSkippedOrShelfBooks()
    {
        var pool = Pool(100, i => B(i, "Příběh", author: 7));
        var profile = DatingRecommender.BuildProfile(Enumerable.Range(1, 5).Select(i => new TasteSignal(B(i, "Příběh", author: 7), 3)));
        var excluded = Enumerable.Range(1000, 50).ToHashSet();

        var result = DatingRecommender.Select(pool, new List<BookDto>(), profile, excluded, new Random(3));

        Assert.All(result, b => Assert.DoesNotContain(b.Id, excluded));
        Assert.Equal(50, result.Count); // zbylo přesně 50 kandidátů
    }

    [Fact]
    public void Select_SmallPool_ReturnsWhatThereIs()
    {
        var result = DatingRecommender.Select(Pool(5), new List<BookDto>(), new TasteProfile(), new HashSet<int>(), new Random(4));
        Assert.Equal(5, result.Count);
    }
}
