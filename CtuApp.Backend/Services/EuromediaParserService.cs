using CtuApp.Backend.Models;
using EFCore.BulkExtensions;
using Microsoft.EntityFrameworkCore;
using System.IO.Compression;
using System.Xml;
using System.Xml.Linq;

namespace CtuApp.Backend.Services;

public class EuromediaParserService(AppDbContext db, ILogger<EuromediaParserService> logger)
{
    public async Task<int> ProcessTitulyZipAsync(string zipFilePath)
    {
        logger.LogInformation("Načítám RAM-safe cache pro Euromedia autory...");

        var authorCache = await db.Authors
            .Where(a => !string.IsNullOrEmpty(a.EuromediaId))
            .ToDictionaryAsync(a => a.EuromediaId!, a => a.Id);

        var existingBookIds = await db.Books
            .Where(b => b.Ean != null)
            .ToDictionaryAsync(b => b.Ean!, b => b.Id);

        using var archive = ZipFile.OpenRead(zipFilePath);
        var xmlEntry = archive.Entries.FirstOrDefault(e => e.Name.EndsWith(".xml", StringComparison.OrdinalIgnoreCase));
        if (xmlEntry == null) return 0;

        using var zipStream = xmlEntry.Open();
        var settings = new XmlReaderSettings { Async = true, IgnoreWhitespace = true };
        using var reader = XmlReader.Create(zipStream, settings);

        var bookBatch = new List<Book>();
        var relationsBatch = new List<BookAuthor>();
        int count = 0;

        while (await reader.ReadAsync())
        {
            if (reader.NodeType == XmlNodeType.Element && reader.Name == "titul")
            {
                if (XNode.ReadFrom(reader) is XElement titulElement)
                {
                    string? ean = titulElement.Element("ean")?.Value;
                    if (string.IsNullOrEmpty(ean)) continue;
                    if (!ean.StartsWith("978") && !ean.StartsWith("979")) continue;

                    // --- FILTR EUROMEDIA PODLE ID ---
                    string? typProduktuId = titulElement.Element("typ-produktu")?.Attribute("id")?.Value;

                    string[] allowedProductIds = { "11", "12", "13", "16", "17" };

                    if (string.IsNullOrEmpty(typProduktuId) || !allowedProductIds.Contains(typProduktuId))
                    {
                        continue; // Není to kniha, zahazujeme záznam
                    }
                    // --------------------------------

                    var book = new Book
                    {
                        Ean = ean,
                        Title = titulElement.Element("nazev")?.Value ?? "Neznámý",
                        Publisher = titulElement.Element("nakladatel")?.Value,
                        Description = titulElement.Element("anotace")?.Value,
                        Series = titulElement.Element("serie")?.Value,
                        UpdatedAt = DateTime.UtcNow
                    };

                    var obrazky = titulElement.Element("obrazky");
                    if (obrazky != null)
                    {
                        book.ImageUrl = obrazky.Element("velky")?.Value ?? obrazky.Element("stredni")?.Value;
                    }

                    if (existingBookIds.TryGetValue(ean, out int existingId))
                    {
                        book.Id = existingId;
                    }
                    bookBatch.Add(book);

                    var autoriElement = titulElement.Element("autori");
                    if (autoriElement != null)
                    {
                        foreach (var autorNode in autoriElement.Elements("autor"))
                        {
                            string euroId = autorNode.Value.Trim();
                            if (!string.IsNullOrEmpty(euroId) && authorCache.TryGetValue(euroId, out int authorId))
                            {
                                relationsBatch.Add(new BookAuthor { Book = book, AuthorId = authorId });
                            }
                        }
                    }

                    if (bookBatch.Count >= 5000)
                    {
                        await SaveBatchAsync(bookBatch, relationsBatch);
                        foreach (var b in bookBatch) existingBookIds[b.Ean!] = b.Id;

                        bookBatch.Clear();
                        relationsBatch.Clear();
                        count += 5000;
                        logger.LogInformation("Zpracováno a uloženo {count} titulů...", count);
                    }
                }
            }
        }

        if (bookBatch.Any()) await SaveBatchAsync(bookBatch, relationsBatch);
        return count + bookBatch.Count;
    }

    private async Task SaveBatchAsync(List<Book> books, List<BookAuthor> relations)
    {
        await db.BulkInsertOrUpdateAsync(books, new BulkConfig
        {
            UpdateByProperties = [nameof(Book.Ean)],
            PropertiesToExcludeOnUpdate = ["CreatedAt"],
            SetOutputIdentity = true
        });

        foreach (var rel in relations)
        {
            rel.BookId = rel.Book.Id;
        }

        await db.BulkInsertOrUpdateAsync(relations, new BulkConfig
        {
            UpdateByProperties = [nameof(BookAuthor.BookId), nameof(BookAuthor.AuthorId)]
        });

        db.ChangeTracker.Clear();
    }

    public async Task<int> ProcessCiselnikyZipAsync(string zipFilePath)
    {
        logger.LogInformation("Zahajuji streamované zpracování číselníků: {path}", zipFilePath);

        using var archive = ZipFile.OpenRead(zipFilePath);
        var xmlEntry = archive.Entries.FirstOrDefault(e => e.Name.EndsWith(".xml", StringComparison.OrdinalIgnoreCase));
        if (xmlEntry == null) return 0;

        using var zipStream = xmlEntry.Open();
        var settings = new XmlReaderSettings { Async = true, IgnoreWhitespace = true };
        using var reader = XmlReader.Create(zipStream, settings);

        var authorBatch = new List<Author>();
        int count = 0;

        while (await reader.ReadAsync())
        {
            if (reader.NodeType == XmlNodeType.Element && reader.LocalName.Equals("autor", StringComparison.OrdinalIgnoreCase))
            {
                if (XNode.ReadFrom(reader) is XElement autorElement)
                {
                    string finalName = autorElement.Value.Trim();
                    if (!string.IsNullOrWhiteSpace(finalName))
                    {
                        var author = new Author
                        {
                            EuromediaId = finalName,
                            Name = finalName
                        };
                        authorBatch.Add(author);
                    }

                    if (authorBatch.Count >= 5000)
                    {
                        var uniqueAuthors = authorBatch.GroupBy(a => a.EuromediaId).Select(g => g.First()).ToList();
                        await SaveAuthorsBatchAsync(uniqueAuthors);
                        count += uniqueAuthors.Count;
                        authorBatch.Clear();
                    }
                }
            }
        }

        if (authorBatch.Any())
        {
            var uniqueAuthors = authorBatch.GroupBy(a => a.EuromediaId).Select(g => g.First()).ToList();
            await SaveAuthorsBatchAsync(uniqueAuthors);
            count += uniqueAuthors.Count;
        }

        return count;
    }

    private async Task SaveAuthorsBatchAsync(List<Author> authors)
    {
        await db.BulkInsertOrUpdateAsync(authors, new BulkConfig
        {
            UpdateByProperties = [nameof(Author.EuromediaId)],
            PropertiesToExcludeOnUpdate = ["Id"]
        });
        db.ChangeTracker.Clear();
    }
}