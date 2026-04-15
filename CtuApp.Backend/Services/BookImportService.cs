using CsvHelper;
using CsvHelper.Configuration;
using CtuApp.Backend.Models;
using Microsoft.EntityFrameworkCore;
using System.Globalization;
using System.Text;
using System.Xml;

namespace CtuApp.Backend.Services;

public class BookImportService(AppDbContext db)
{
    // -----------------------------------------------------------------------
    // BUG FIX #2 — The cache is cleared alongside ChangeTracker.Clear().
    // Previously, Author entities survived in the cache after the tracker was
    // cleared, leaving them Detached. Adding a Detached entity to a new Book
    // caused EF Core to silently discard the relationship or throw on SaveChanges.
    // -----------------------------------------------------------------------
    private readonly Dictionary<string, Author> _authorCache = new();

    public async Task<int> ImportCsvAsync(string filePath)
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

        // Načtení existujících knih (předpokládám, že jsi už přejmenoval Isbn na Ean v modelu)
        var existingBooks = await db.Books
            .Include(b => b.Authors)
            .Where(b => b.Ean != null) // Jen ty, co mají Ean
            .ToDictionaryAsync(b => b.Ean!); // Vykřičník říká "vím, že to není null"

        var config = new CsvConfiguration(CultureInfo.GetCultureInfo("cs-CZ"))
        {
            Delimiter = ";",
            HasHeaderRecord = true,
            MissingFieldFound = null,
            PrepareHeaderForMatch = args => args.Header.ToLower(),

            // TADY JE TA OPRAVA:
            Quote = '\0', // Deaktivuje uvozovky jako speciální znak
            Mode = CsvMode.NoEscape // Vypne escapování uvozovek
        };

        using var reader = new StreamReader(filePath, Encoding.GetEncoding("windows-1250"));
        using var csv = new CsvReader(reader, config);

        int count = 0;
        await foreach (var record in csv.GetRecordsAsync<dynamic>())
        {
            var dict = (IDictionary<string, object>)record;

            // OPRAVA: Musí být "ean" (malými), protože máš v configu .ToLower()
            string? ean = dict.TryGetValue("ean", out var eanVal) ? eanVal?.ToString() : null;

            if (string.IsNullOrEmpty(ean)) continue;

            existingBooks.TryGetValue(ean, out var book);
            await ProcessRecord(dict, ean, book);

            count++;

            if (count % 2000 == 0)
            {
                await db.SaveChangesAsync();
            }
        }

        await db.SaveChangesAsync();
        return count;
    }

    private async Task ProcessRecord(IDictionary<string, object> dict, string ean, Book? existing)
    {
        var book = existing ?? new Book { Ean = ean };

        if (dict.TryGetValue("titul", out var t)) book.Title = t?.ToString() ?? "Neznámý";
        if (dict.TryGetValue("nakladatel", out var pub)) book.Publisher = pub?.ToString();

        // Zpracování autorů (v CSV je "Autor", po ToLower() je to "autor")
        if (dict.TryGetValue("autor", out var autObj) && autObj != null)
        {
            var names = autObj.ToString()!.Split(',', StringSplitOptions.TrimEntries);
            foreach (var name in names)
            {
                if (!book.Authors.Any(a => a.Name == name))
                {
                    if (!_authorCache.TryGetValue(name, out var author))
                    {
                        author = await db.Authors.FirstOrDefaultAsync(a => a.Name == name)
                                 ?? new Author { Name = name };
                        _authorCache[name] = author;
                    }
                    book.Authors.Add(author);
                }
            }
        }
        if (string.IsNullOrEmpty(book.ImageUrl) && !string.IsNullOrEmpty(ean))
        {
            book.ImageUrl = $"https://covers.openlibrary.org/b/isbn/{ean}-L.jpg?default=404";
        }

        book.UpdatedAt = DateTime.UtcNow;
        if (existing == null) db.Books.Add(book);
    }

    // =========================================================================
    // XML import (unchanged logic, but _authorCache.Clear() added after batch)
    // =========================================================================
    public async Task<int> ImportXmlAsync(string filePath)
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        var settings = new XmlReaderSettings { Async = true, IgnoreWhitespace = true };

        using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read);
        using var reader = XmlReader.Create(stream, settings);

        int count = 0;
        _authorCache.Clear();

        while (await reader.ReadAsync())
        {
            if (reader.NodeType == XmlNodeType.Element && reader.Name == "Product")
            {
                var book = await ParseProductAsync(reader.ReadSubtree());
                if (book != null)
                {
                    await UpsertBookAsync(book);
                    count++;
                }
            }

            if (count % 500 == 0 && count > 0)
            {
                await db.SaveChangesAsync();
                db.ChangeTracker.Clear();
                _authorCache.Clear(); // Same fix applied here
            }
        }

        await db.SaveChangesAsync();
        return count;
    }

    private async Task UpsertBookAsync(Book newBook)
    {
        var existing = await db.Books
                               .Include(b => b.Authors)
                               .FirstOrDefaultAsync(b => b.Ean == newBook.Ean);
        if (existing == null)
        {
            db.Books.Add(newBook);
        }
        else
        {
            existing.Title = newBook.Title;
            existing.Description = newBook.Description;
            existing.ImageUrl = newBook.ImageUrl;
            existing.Publisher = newBook.Publisher;
            existing.UpdatedAt = DateTime.UtcNow;
        }
    }

    private async Task<Book?> ParseProductAsync(XmlReader reader)
    {
        var book = new Book { Authors = new List<Author>() };

        while (reader.Read())
        {
            if (reader.NodeType != XmlNodeType.Element) continue;

            switch (reader.Name)
            {
                case "ProductIdentifier":
                    var idType = "";
                    var idValue = "";
                    using (var sub = reader.ReadSubtree())
                    {
                        while (sub.Read())
                        {
                            if (sub.Name == "ProductIDType") idType = sub.ReadElementContentAsString();
                            if (sub.Name == "IDValue") idValue = sub.ReadElementContentAsString();
                        }
                    }
                    if (idType == "03") book.Ean = idValue;
                    break;

                case "TitleText":
                    book.Title = reader.ReadElementContentAsString();
                    break;

                case "Contributor":
                    using (var sub = reader.ReadSubtree())
                    {
                        while (sub.Read())
                        {
                            if (sub.Name == "PersonName")
                            {
                                var name = sub.ReadElementContentAsString();
                                if (!_authorCache.TryGetValue(name, out var author))
                                {
                                    author = await db.Authors.FirstOrDefaultAsync(a => a.Name == name)
                                             ?? new Author { Name = name };
                                    _authorCache[name] = author;
                                }
                                book.Authors.Add(author);
                            }
                        }
                    }
                    break;

                case "Text":
                    book.Description = reader.ReadElementContentAsString();
                    break;

                case "MediaFile":
                    var type = "";
                    var link = "";
                    using (var sub = reader.ReadSubtree())
                    {
                        while (sub.Read())
                        {
                            if (sub.Name == "MediaFileTypeCode") type = sub.ReadElementContentAsString();
                            if (sub.Name == "MediaFileLink") link = sub.ReadElementContentAsString();
                        }
                    }
                    if (type == "04") book.ImageUrl = link;
                    break;

                case "PublisherName":
                    book.Publisher = reader.ReadElementContentAsString();
                    break;
            }
        }

        return string.IsNullOrEmpty(book.Ean) ? null : book;
    }
}