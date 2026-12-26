using System.Security.Claims;
using CtuApp.Backend.Controllers;
using CtuApp.Backend.Models;
using CtuApp.Backend.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace CtuApp.Backend.Tests;

/// <summary>
/// Volitelný test proti skutečnému PostgreSQL (CTU_TEST_PG = connection string na PRÁZDNOU testovací databázi):
/// cache seznamky přidává knihy autorů z poliček, doporučování je nabídne, odmítnutá kniha se nenabídne a skip se uloží.
/// </summary>
public class PostgresDatingTests
{
    private static readonly string? Conn = Environment.GetEnvironmentVariable("CTU_TEST_PG");
    private static AppDbContext NewDb() => new(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(Conn).Options);

    [Fact]
    public async Task Seznamka_cache_a_doporuceni_proti_PostgreSQL_volitelne()
    {
        if (string.IsNullOrEmpty(Conn)) return;

        await using (var db = NewDb())
        {
            await db.Database.EnsureDeletedAsync();
            await db.Database.MigrateAsync();
        }

        int[] aBooks;
        await using (var seed = NewDb())
        {
            var a = new Author { Name = "Oblíbený autor" };
            var other = new Author { Name = "Jiný autor" };
            seed.Authors.AddRange(a, other);
            var books = new List<Book>();
            for (var i = 0; i < 25; i++)
                books.Add(new Book { Ean = $"978800000{i:D4}", Title = $"A{i}", Description = "Příběh o detektivovi", ImageUrl = "http://x/y.jpg",
                    BookAuthors = { new BookAuthor { Author = a } } });
            for (var i = 0; i < 40; i++)
                books.Add(new Book { Ean = $"978900000{i:D4}", Title = $"B{i}", Description = "Kuchařka", ImageUrl = "http://x/z.jpg",
                    BookAuthors = { new BookAuthor { Author = other } } });
            seed.Books.AddRange(books);
            await seed.SaveChangesAsync();
            aBooks = books.Take(25).Select(b => b.Id).ToArray();
            // Jiný uživatel má na poličce knihu autora A.
            seed.user_books.Add(new User_Book { DeviceId = "someone", BookId = aBooks[0], Status = nameof(BookStatus.Precteno) });
            await seed.SaveChangesAsync();
        }

        var cache = new MemoryCache(new MemoryCacheOptions());
        await using (var db = NewDb())
            await new DatingCacheService(db, cache, NullLogger<DatingCacheService>.Instance).RefreshCacheAsync();

        var pool = cache.Get<List<BookDto>>(DatingCacheService.PoolKey)!;
        // Nejnovějších 10 knih autora A (nejvyšší Id) je v poolu bez ohledu na náhodný vzorek.
        foreach (var id in aBooks.OrderByDescending(x => x).Take(10))
            Assert.Contains(pool, b => b.Id == id && b.Authors.Any(x => x.Name == "Oblíbený autor"));
        Assert.Equal(pool.Count, pool.Select(b => b.Id).Distinct().Count());

        BooksController Controller(AppDbContext db, string device) => new(db, new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["GoogleBooks:ApiKey"] = "x" }).Build(),
            NullLogger<BooksController>.Instance, null!, cache, null!)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("DeviceId", device)], "test")) },
            },
        };

        // Uživatel s poličkou plnou autora A dostane víc knih autora A; odmítnutá kniha se nenabídne.
        await using (var db = NewDb())
        {
            for (var i = 0; i < 4; i++)
                db.user_books.Add(new User_Book { DeviceId = "me", BookId = aBooks[i], Status = nameof(BookStatus.Precteno) });
            await db.SaveChangesAsync();
        }
        var skippedId = aBooks.OrderByDescending(x => x).First();
        await using (var db = NewDb())
            Assert.IsType<NoContentResult>(await Controller(db, "me").SkipDatingBook(skippedId, CancellationToken.None));
        await using (var db = NewDb())
            Assert.IsType<NoContentResult>(await Controller(db, "me").SkipDatingBook(skippedId, CancellationToken.None)); // duplicita nevadí
        await using (var db = NewDb())
            Assert.Equal(1, await db.DatingSkips.CountAsync(d => d.DeviceId == "me"));

        await using (var db = NewDb())
        {
            var ok = Assert.IsType<OkObjectResult>(await Controller(db, "me").GetDatingBooks(CancellationToken.None));
            var result = Assert.IsAssignableFrom<List<BookDto>>(ok.Value);
            Assert.DoesNotContain(result, b => b.Id == skippedId);
            Assert.DoesNotContain(result, b => aBooks.Take(4).Contains(b.Id));
            Assert.True(result.Count(b => b.Authors.Any(x => x.Name == "Oblíbený autor")) >= 5);
        }
    }
}
