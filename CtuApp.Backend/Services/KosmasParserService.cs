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
        logger.LogInformation("Zahajuji streamované (RAM-safe) zpracování Kosmas feedu: {path}", zipFilePath);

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
        // Kniha -> jméno autora. V tuto chvíli ještě neznáme ani Book.Id, ani Author.Id.
        var pendingAuthorLinks = new List<(Book Book, string AuthorName)>();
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

                    bookBatch.Add(book);

                    var authorNodes = productEl.Elements().Where(e => e.Name.LocalName.Equals("Contributor", StringComparison.OrdinalIgnoreCase) &&
                                      e.Elements().Any(x => x.Name.LocalName.Equals("ContributorRole", StringComparison.OrdinalIgnoreCase) && x.Value == "A01"));

                    foreach (var aNode in authorNodes)
                    {
                        string? authorName = aNode.Elements().FirstOrDefault(e => e.Name.LocalName.Equals("PersonName", StringComparison.OrdinalIgnoreCase))?.Value?.Trim();

                        if (!string.IsNullOrEmpty(authorName))
                        {
                            pendingAuthorLinks.Add((book, authorName));
                        }
                    }

                    if (bookBatch.Count >= 5000)
                    {
                        await SaveKosmasBatchAsync(bookBatch, pendingAuthorLinks);
                        count += bookBatch.Count;
                        logger.LogInformation("Kosmas: Zpracováno {count} titulů...", count);

                        bookBatch.Clear();
                        pendingAuthorLinks.Clear();
                    }
                }
            }
        }

        if (bookBatch.Count > 0)
        {
            await SaveKosmasBatchAsync(bookBatch, pendingAuthorLinks);
            count += bookBatch.Count;
        }

        return count;
    }

    private async Task SaveKosmasBatchAsync(List<Book> books, List<(Book Book, string AuthorName)> authorLinks)
    {
        // 1) Autoři - insert/update podle jména. EFCore.BulkExtensions doplní Author.Id
        //    do objektů v paměti (nové i existující).
        Dictionary<string, int> authorIdByName = new();

        if (authorLinks.Count > 0)
        {
            var uniqueAuthors = authorLinks
                .Select(l => l.AuthorName)
                .Distinct()
                .Select(name => new Author { Name = name })
                .ToList();

            await db.BulkInsertOrUpdateAsync(uniqueAuthors, new BulkConfig
            {
                UpdateByProperties = [nameof(Author.Name)],
                SetOutputIdentity = true
            });

            authorIdByName = uniqueAuthors.ToDictionary(a => a.Name, a => a.Id);
        }

        // 2) Knihy - insert/update podle EAN. EFCore.BulkExtensions doplní Book.Id.
        await db.BulkInsertOrUpdateAsync(books, new BulkConfig
        {
            UpdateByProperties = [nameof(Book.Ean)],
            PropertiesToExcludeOnUpdate = ["CreatedAt"],
            SetOutputIdentity = true
        });

        // 3) Sestavení vazeb Book<->Author s nově doplněnými Id
        if (authorLinks.Count > 0)
        {
            var relations = new List<BookAuthor>();
            foreach (var link in authorLinks)
            {
                if (authorIdByName.TryGetValue(link.AuthorName, out int authorId))
                {
                    relations.Add(new BookAuthor { BookId = link.Book.Id, AuthorId = authorId });
                }
            }

            var uniqueRelations = relations
                .Where(r => r.BookId > 0 && r.AuthorId > 0)
                .GroupBy(r => new { r.BookId, r.AuthorId })
                .Select(g => g.First())
                .ToList();

            if (uniqueRelations.Count > 0)
            {
                await db.BulkInsertOrUpdateAsync(uniqueRelations, new BulkConfig
                {
                    UpdateByProperties = [nameof(BookAuthor.BookId), nameof(BookAuthor.AuthorId)]
                });
            }
        }

        db.ChangeTracker.Clear();
    }
}