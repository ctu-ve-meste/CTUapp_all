using CtuApp.Backend.Models;
using EFCore.BulkExtensions;
using Microsoft.EntityFrameworkCore;
using System.IO.Compression;
using System.Xml;
using System.Xml.Linq;

namespace CtuApp.Backend.Services;

public class KosmasParserService(AppDbContext db, ILogger<KosmasParserService> logger)
{
    public async Task<int> ProcessZipAsync(string zipFilePath)
    {
        logger.LogInformation("Načítám RAM cache knih a autorů pro Kosmas...");

        var existingBooks = await db.Books
            .Where(b => b.Ean != null)
            .ToDictionaryAsync(b => b.Ean!, b => b.Id);

        var authorCache = await db.Authors.ToDictionaryAsync(a => a.Name, a => a.Id);

        using var archive = ZipFile.OpenRead(zipFilePath);
        var xmlEntry = archive.Entries.FirstOrDefault(e => e.Name.EndsWith(".xml", StringComparison.OrdinalIgnoreCase));
        if (xmlEntry == null)
        {
            logger.LogError("Kosmas ZIP neobsahuje žádné XML.");
            return 0;
        }

        using var zipStream = xmlEntry.Open();
        var settings = new XmlReaderSettings { Async = true, IgnoreWhitespace = true };
        using var reader = XmlReader.Create(zipStream, settings);

        var bookBatch = new List<Book>();
        var authorBatch = new List<Author>();
        var relationsBatch = new List<BookAuthor>();
        int count = 0;

        while (await reader.ReadAsync())
        {
            if (reader.NodeType == XmlNodeType.Element && reader.LocalName.Equals("Product", StringComparison.OrdinalIgnoreCase))
            {
                if (XNode.ReadFrom(reader) is XElement productEl)
                {
                    string? ean = productEl.Elements().Where(e => e.Name.LocalName.Equals("ProductIdentifier", StringComparison.OrdinalIgnoreCase))
                        .FirstOrDefault(e => e.Elements().Any(x => x.Name.LocalName.Equals("ProductIDType", StringComparison.OrdinalIgnoreCase) && x.Value == "03"))?
                        .Elements().FirstOrDefault(e => e.Name.LocalName.Equals("IDValue", StringComparison.OrdinalIgnoreCase))?.Value;

                    if (string.IsNullOrEmpty(ean)) continue;
                    if (!ean.StartsWith("978") && !ean.StartsWith("979")) continue;

                    //filtr podle ProductForm, pouze knihy
                    string? productForm = productEl.Elements().FirstOrDefault(e => e.Name.LocalName.Equals("ProductForm", StringComparison.OrdinalIgnoreCase))?.Value;
                    if (string.IsNullOrEmpty(productForm) || !productForm.StartsWith("B", StringComparison.OrdinalIgnoreCase))
                    {
                        continue; 
                    }

                    string title = productEl.Elements().Where(e => e.Name.LocalName.Equals("Title", StringComparison.OrdinalIgnoreCase))
                        .FirstOrDefault(e => e.Elements().Any(x => x.Name.LocalName.Equals("TitleType", StringComparison.OrdinalIgnoreCase) && x.Value == "01"))?
                        .Elements().FirstOrDefault(e => e.Name.LocalName.Equals("TitleText", StringComparison.OrdinalIgnoreCase))?.Value ?? "Neznámý titul";

                    string? description = productEl.Elements().Where(e => e.Name.LocalName.Equals("OtherText", StringComparison.OrdinalIgnoreCase))
                        .FirstOrDefault(e => e.Elements().Any(x => x.Name.LocalName.Equals("TextTypeCode", StringComparison.OrdinalIgnoreCase) && x.Value == "01"))?
                        .Elements().FirstOrDefault(e => e.Name.LocalName.Equals("Text", StringComparison.OrdinalIgnoreCase))?.Value;

                    string? imageUrl = productEl.Elements().Where(e => e.Name.LocalName.Equals("MediaFile", StringComparison.OrdinalIgnoreCase))
                        .FirstOrDefault(e => e.Elements().Any(x => x.Name.LocalName.Equals("MediaFileTypeCode", StringComparison.OrdinalIgnoreCase) && x.Value == "04"))?
                        .Elements().FirstOrDefault(e => e.Name.LocalName.Equals("MediaFileLink", StringComparison.OrdinalIgnoreCase))?.Value;

                    string? publisher = productEl.Elements().Where(e => e.Name.LocalName.Equals("Publisher", StringComparison.OrdinalIgnoreCase))
                        .FirstOrDefault(e => e.Elements().Any(x => x.Name.LocalName.Equals("PublishingRole", StringComparison.OrdinalIgnoreCase) && x.Value == "01"))?
                        .Elements().FirstOrDefault(e => e.Name.LocalName.Equals("PublisherName", StringComparison.OrdinalIgnoreCase))?.Value;

                    // EXTRAKCE SÉRIE (Standard ONIX 2.1)
                    string? series = productEl.Elements().FirstOrDefault(e => e.Name.LocalName.Equals("Series", StringComparison.OrdinalIgnoreCase))?
                        .Elements().FirstOrDefault(e => e.Name.LocalName.Equals("TitleOfSeries", StringComparison.OrdinalIgnoreCase))?.Value;

                    var book = new Book
                    {
                        Ean = ean,
                        Title = title,
                        Description = description,
                        ImageUrl = imageUrl,
                        Publisher = publisher,
                        Series = series, // Uložení série
                        UpdatedAt = DateTime.UtcNow
                    };

                    if (existingBooks.TryGetValue(ean, out int existingId)) book.Id = existingId;
                    bookBatch.Add(book);

                    var authorNodes = productEl.Elements().Where(e => e.Name.LocalName.Equals("Contributor", StringComparison.OrdinalIgnoreCase) &&
                                      e.Elements().Any(x => x.Name.LocalName.Equals("ContributorRole", StringComparison.OrdinalIgnoreCase) && x.Value == "A01"));

                    foreach (var aNode in authorNodes)
                    {
                        string? authorName = aNode.Elements().FirstOrDefault(e => e.Name.LocalName.Equals("PersonName", StringComparison.OrdinalIgnoreCase))?.Value?.Trim();

                        if (!string.IsNullOrEmpty(authorName))
                        {
                            if (!authorCache.TryGetValue(authorName, out int authorId))
                            {
                                // Dočasná vazba bez ID (doplníme po BulkInsertu autorů)
                                var newAuthor = new Author { Name = authorName };
                                authorBatch.Add(newAuthor);
                                relationsBatch.Add(new BookAuthor { Book = book, Author = newAuthor });
                            }
                            else
                            {
                                relationsBatch.Add(new BookAuthor { Book = book, AuthorId = authorId });
                            }
                        }
                    }

                    if (bookBatch.Count >= 5000)
                    {
                        await SaveKosmasBatchAsync(bookBatch, authorBatch, relationsBatch, existingBooks, authorCache);
                        count += 5000;
                        logger.LogInformation("Kosmas: Zpracováno {count} titulů...", count);
                    }
                }
            }
        }

        if (bookBatch.Any())
        {
            await SaveKosmasBatchAsync(bookBatch, authorBatch, relationsBatch, existingBooks, authorCache);
            count += bookBatch.Count;
        }

        return count;
    }

    private async Task SaveKosmasBatchAsync(List<Book> books, List<Author> authors, List<BookAuthor> relations,
        Dictionary<string, int> bookCache, Dictionary<string, int> authorCache)
    {
        if (authors.Any())
        {
            var uniqueNewAuthors = authors.GroupBy(a => a.Name).Select(g => g.First()).ToList();

            await db.BulkInsertOrUpdateAsync(uniqueNewAuthors, new BulkConfig
            {
                UpdateByProperties = [nameof(Author.Name)],
                PropertiesToExcludeOnUpdate = ["Id"],
                SetOutputIdentity = true
            });

            foreach (var a in uniqueNewAuthors) authorCache[a.Name] = a.Id;

            // DOPLNĚNÍ ID AUTORŮ DO VAZBEB
            foreach (var rel in relations.Where(r => r.AuthorId == 0 && r.Author != null))
            {
                if (authorCache.TryGetValue(rel.Author.Name, out int aId)) rel.AuthorId = aId;
            }
        }

        await db.BulkInsertOrUpdateAsync(books, new BulkConfig
        {
            UpdateByProperties = [nameof(Book.Ean)],
            PropertiesToExcludeOnUpdate = ["Id", "CreatedAt"],
            SetOutputIdentity = true
        });

        foreach (var b in books) bookCache[b.Ean!] = b.Id;

        // DOPLNĚNÍ ID KNIH DO VAZBEB
        foreach (var rel in relations)
        {
            rel.BookId = rel.Book.Id;
        }

        if (relations.Any())
        {
            var uniqueRelations = relations
                .Where(r => r.BookId > 0 && r.AuthorId > 0)
                .GroupBy(r => new { r.BookId, r.AuthorId })
                .Select(g => g.First())
                .ToList();

            await db.BulkInsertOrUpdateAsync(uniqueRelations, new BulkConfig
            {
                UpdateByProperties = [nameof(BookAuthor.BookId), nameof(BookAuthor.AuthorId)]
            });
        }

        books.Clear();
        authors.Clear();
        relations.Clear();
        db.ChangeTracker.Clear();
    }
}