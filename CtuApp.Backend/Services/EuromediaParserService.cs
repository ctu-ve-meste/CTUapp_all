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
        logger.LogInformation("Zahajuji streamované (RAM-safe) zpracování titulů Euromedia: {path}", zipFilePath);

        using var archive = ZipFile.OpenRead(zipFilePath);
        var xmlEntry = archive.Entries.FirstOrDefault(e => e.Name.EndsWith(".xml", StringComparison.OrdinalIgnoreCase));
        if (xmlEntry == null) return 0;

        using var zipStream = xmlEntry.Open();
        var settings = new XmlReaderSettings { Async = true, IgnoreWhitespace = true };
        using var reader = XmlReader.Create(zipStream, settings);

        var bookBatch = new List<Book>();
        // Kniha -> EuromediaId autora. V tuto chvíli ještě neznáme ani Book.Id, ani Author.Id.
        var pendingAuthorLinks = new List<(Book Book, string EuromediaAuthorId)>();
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

                    bookBatch.Add(book);

                    var autoriElement = titulElement.Element("autori_v2");
                    if (autoriElement != null)
                    {
                        foreach (var autorNode in autoriElement.Elements("autor"))
                        {
                            string euroId = autorNode.Attribute("id")?.Value.Trim() ?? "";
                            if (!string.IsNullOrEmpty(euroId) && euroId.StartsWith("AU"))
                            {
                                pendingAuthorLinks.Add((book, euroId));
                            }
                        }
                    }

                    if (bookBatch.Count >= 5000)
                    {
                        await SaveBatchAsync(bookBatch, pendingAuthorLinks);
                        count += bookBatch.Count;
                        logger.LogInformation("Zpracováno a uloženo {count} titulů...", count);

                        bookBatch.Clear();
                        pendingAuthorLinks.Clear();
                    }
                }
            }
        }

        if (bookBatch.Count > 0)
        {
            await SaveBatchAsync(bookBatch, pendingAuthorLinks);
            count += bookBatch.Count;
        }

        return count;
    }

    private async Task SaveBatchAsync(List<Book> books, List<(Book Book, string EuromediaAuthorId)> authorLinks)
    {
        // 1) Knihy - insert/update podle EAN. EFCore.BulkExtensions doplní Book.Id do objektů v paměti.
        await db.BulkInsertOrUpdateAsync(books, new BulkConfig
        {
            UpdateByProperties = [nameof(Book.Ean)],
            PropertiesToExcludeOnUpdate = ["CreatedAt"],
            SetOutputIdentity = true
        });

        if (authorLinks.Count == 0)
        {
            db.ChangeTracker.Clear();
            return;
        }

        // 2) Autoři pro tuto dávku už existují (byli založeni v ProcessCiselnikyZipAsync).
        //    Zde je jen dohledáváme podle EuromediaId, aby nám bulk operace doplnila jejich Id.
        //    Name při update NEpřepisujeme, aby se nezničila skutečná hodnota.
        var uniqueAuthorStubs = authorLinks
            .Select(l => l.EuromediaAuthorId)
            .Distinct()
            .Select(euroId => new Author { EuromediaId = euroId, Name = euroId })
            .ToList();

        await db.BulkInsertOrUpdateAsync(uniqueAuthorStubs, new BulkConfig
        {
            UpdateByProperties = [nameof(Author.Name)],
            SetOutputIdentity = true
        });

        var authorIdByEuroId = uniqueAuthorStubs.ToDictionary(a => a.EuromediaId!, a => a.Id);

        // 3) Sestavení vazeb Book<->Author s nově doplněnými Id
        var relations = new List<BookAuthor>();
        foreach (var link in authorLinks)
        {
            if (authorIdByEuroId.TryGetValue(link.EuromediaAuthorId, out int authorId))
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
                    string euroId = autorElement.Attribute("id")?.Value.Trim() ?? "";
                    string jmeno = autorElement.Attribute("jmeno")?.Value.Trim() ?? autorElement.Value.Trim();

                    if (!string.IsNullOrWhiteSpace(euroId) && euroId.StartsWith("AU"))
                    {
                        var author = new Author
                        {
                            EuromediaId = euroId,
                            Name = jmeno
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
            UpdateByProperties = [nameof(Author.Name)], 
            PropertiesToExcludeOnUpdate = ["Id"]
        });
        db.ChangeTracker.Clear();
    }
}