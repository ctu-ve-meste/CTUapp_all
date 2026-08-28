using CtuApp.Backend.Models;
using EFCore.BulkExtensions;
using Microsoft.EntityFrameworkCore;
using System.Xml;
using System.Xml.Linq;

namespace CtuApp.Backend.Services;

public class NkpParserService(AppDbContext db, ILogger<NkpParserService> logger)
{
    private static readonly XNamespace Oai = "http://www.openarchives.org/OAI/2.0/";
    private static readonly XNamespace Marc = "http://www.loc.gov/MARC21/slim";

    public async Task<int> ProcessDirectoryAsync(string pagesDirectory)
    {
        logger.LogInformation("Zahajuji streamované (RAM-safe) zpracování NKP feedu (MARC21): {path}", pagesDirectory);

        var pageFiles = Directory.EnumerateFiles(pagesDirectory, "*.xml").OrderBy(f => f).ToList();
        if (pageFiles.Count == 0)
        {
            logger.LogWarning("NKP: Adresář {path} neobsahuje žádné XML stránky ke zpracování.", pagesDirectory);
            return 0;
        }

        // ZMĚNA: Použití Dictionary pro deduplikaci EANů v rámci dávky
        var bookBatch = new Dictionary<string, Book>();
        var bookAuthorsMap = new Dictionary<string, HashSet<string>>();
        int count = 0;

        foreach (var pageFile in pageFiles)
        {
            using var fileStream = File.OpenRead(pageFile);
            var settings = new XmlReaderSettings { Async = true, IgnoreWhitespace = true };
            using var reader = XmlReader.Create(fileStream, settings);

            while (await reader.ReadAsync())
            {
                if (reader.NodeType != XmlNodeType.Element || reader.LocalName != "record" || reader.NamespaceURI != Oai.NamespaceName)
                    continue;

                if (XNode.ReadFrom(reader) is not XElement recordElement) continue;

                string? status = (string?)recordElement.Element(Oai + "header")?.Attribute("status");
                if (string.Equals(status, "deleted", StringComparison.OrdinalIgnoreCase)) continue;

                var marcRecord = recordElement.Element(Oai + "metadata")?.Element(Marc + "record");
                if (marcRecord == null) continue;

                var (book, authorNames) = MapMarcRecordToBook(marcRecord);
                if (book == null) continue;

                // ZMĚNA: Deduplikace a slučování autorů ke stejnému EANu
                if (!bookBatch.ContainsKey(book.Ean))
                {
                    bookBatch[book.Ean] = book;
                    bookAuthorsMap[book.Ean] = new HashSet<string>();
                }

                foreach (var authorName in authorNames)
                {
                    bookAuthorsMap[book.Ean].Add(authorName);
                }

                if (bookBatch.Count >= 5000)
                {
                    await PrepareAndSaveBatchAsync(bookBatch, bookAuthorsMap);
                    count += bookBatch.Count;
                    logger.LogInformation("NKP: Zpracováno a uloženo {count} titulů...", count);

                    bookBatch.Clear();
                    bookAuthorsMap.Clear();
                }
            }
        }

        if (bookBatch.Count > 0)
        {
            await PrepareAndSaveBatchAsync(bookBatch, bookAuthorsMap);
            count += bookBatch.Count;
        }

        logger.LogInformation("NKP: Zpracování dokončeno, celkem {count} titulů.", count);
        return count;
    }
    private async Task PrepareAndSaveBatchAsync(Dictionary<string, Book> bookBatch, Dictionary<string, HashSet<string>> bookAuthorsMap)
    {
        var booksToSave = bookBatch.Values.ToList();
        var authorLinksToSave = new List<(Book Book, string AuthorName)>();

        foreach (var b in booksToSave)
        {
            foreach (var authorName in bookAuthorsMap[b.Ean])
            {
                authorLinksToSave.Add((b, authorName));
            }
        }

        await SaveBatchAsync(booksToSave, authorLinksToSave);
    }

    private async Task SaveBatchAsync(List<Book> books, List<(Book Book, string AuthorName)> authorLinks)
    {
        // 1) Autoři - insert/update podle jména. NKP neposkytuje stabilní číselné ID tak jako
        //    Euromedia (viz Author.EuromediaId), párujeme tedy jménem - stejně jako u Kosmasu.
        //    (MARC podpole 100/700 $7 nese autoritní záznam NKP, který by byl spolehlivější
        //    klíč než jméno, ale model Author pro něj zatím nemá vyhrazené pole.)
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

        // 2) Knihy - insert/update podle EAN. ImageUrl a Description vylučujeme z UPDATE větve:
        //    záznamy NKP prakticky nikdy neobsahují obálku (pole 856 vede na digitalizovaný
        //    dokument nebo e-knihu, ne na obrázek obálky) a anotaci (pole 520) mají jen zřídka.
        //    Bez tohoto vyloučení by noční import NKP mohl přepsat bohatší data
        //    z Kosmasu/Euromedie hodnotou null.
        await db.BulkInsertOrUpdateAsync(books, new BulkConfig
        {
            UpdateByProperties = [nameof(Book.Ean)],
            PropertiesToExcludeOnUpdate = [nameof(Book.CreatedAt), nameof(Book.ImageUrl), nameof(Book.Description)],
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

    private static (Book? Book, List<string> AuthorNames) MapMarcRecordToBook(XElement marcRecord)
    {
        string? ean = GetDatafields(marcRecord, "020")
            .Select(df => GetSubfield(df, "a"))
            .Where(v => !string.IsNullOrWhiteSpace(v))
            .Select(v => NormalizeToEan13(v!))
            .FirstOrDefault(v => v != null);

        if (string.IsNullOrEmpty(ean)) return (null, []);

        var field245 = GetDatafields(marcRecord, "245").FirstOrDefault();
        string title = BuildTitle(field245);

        string? publisher =
            GetDatafields(marcRecord, "264").Where(df => (string?)df.Attribute("ind2") == "1")
                .Select(df => GetSubfield(df, "b")).FirstOrDefault(v => !string.IsNullOrWhiteSpace(v))
            ?? GetDatafields(marcRecord, "260")
                .Select(df => GetSubfield(df, "b")).FirstOrDefault(v => !string.IsNullOrWhiteSpace(v));

        string? series =
            GetDatafields(marcRecord, "490").Select(df => GetSubfield(df, "a")).FirstOrDefault(v => !string.IsNullOrWhiteSpace(v))
            ?? GetDatafields(marcRecord, "830").Select(df => GetSubfield(df, "a")).FirstOrDefault(v => !string.IsNullOrWhiteSpace(v));

        var field520 = GetDatafields(marcRecord, "520").FirstOrDefault();
        string? description = null;
        if (field520 != null)
        {
            string a = GetSubfield(field520, "a") ?? "";
            string? b = GetSubfield(field520, "b");
            description = string.IsNullOrWhiteSpace(b) ? a : $"{a} {b}";
            description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        }

        var book = new Book
        {
            Ean = ean,
            Title = title,
            Publisher = CleanMarcText(publisher),
            Series = CleanMarcText(series),
            Description = description,
            UpdatedAt = DateTime.UtcNow
            // ImageUrl se z NKP dat nenačítá - viz komentář u BulkConfig v SaveBatchAsync.
        };

        var authorNames = new List<string>();

        // Pole 100 (Main Entry - Personal Name) = hlavní autor, bereme bez podmínek.
        string? mainAuthor = GetDatafields(marcRecord, "100")
            .Select(df => CleanAuthorName(GetSubfield(df, "a")))
            .FirstOrDefault(v => !string.IsNullOrWhiteSpace(v));
        if (mainAuthor != null) authorNames.Add(mainAuthor);

        // Pole 700 (Added Entry) míchá spoluautory, editory, překladatele atd.
        // Bereme jen kód $4 = "aut" (skutečný spoluautor) - obdoba filtru Kosmas na roli "A01".
        foreach (var field700 in GetDatafields(marcRecord, "700"))
        {
            if (!GetSubfields(field700, "4").Any(code => code.Equals("aut", StringComparison.OrdinalIgnoreCase))) continue;

            string? name = CleanAuthorName(GetSubfield(field700, "a"));
            if (name != null) authorNames.Add(name);
        }

        return (book, authorNames.Distinct().ToList());
    }

    // --- Pomocné metody pro čtení MARC21 XML ---

    private static IEnumerable<XElement> GetDatafields(XElement record, string tag) =>
        record.Elements(Marc + "datafield").Where(df => (string?)df.Attribute("tag") == tag);

    private static string? GetSubfield(XElement datafield, string code) =>
        datafield.Elements(Marc + "subfield").FirstOrDefault(sf => (string?)sf.Attribute("code") == code)?.Value;

    private static IEnumerable<string> GetSubfields(XElement datafield, string code) =>
        datafield.Elements(Marc + "subfield").Where(sf => (string?)sf.Attribute("code") == code).Select(sf => sf.Value);

    private static string BuildTitle(XElement? field245)
    {
        string? main = field245 != null ? CleanMarcText(GetSubfield(field245, "a")) : null;
        string? sub = field245 != null ? CleanMarcText(GetSubfield(field245, "b")) : null;

        string result = main ?? "";
        if (!string.IsNullOrEmpty(sub))
        {
            result = string.IsNullOrEmpty(result) ? sub : $"{result}: {sub}";
        }

        return string.IsNullOrWhiteSpace(result) ? "Neznámý" : result;
    }

    private static string? CleanAuthorName(string? rawName)
    {
        if (string.IsNullOrWhiteSpace(rawName)) return null;
        // MARC $a u jmen s následujícím podpolem $d (data) končí čárkou, např. "Čížek, Karel,"
        string cleaned = rawName.Trim().TrimEnd(',').Trim();
        return string.IsNullOrWhiteSpace(cleaned) ? null : cleaned;
    }

    private static string? CleanMarcText(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        // Odstranění koncové ISBD interpunkce (" /", " :", " ;"), která v MARC odděluje podpole,
        // ale v čistém zobrazovaném textu (např. názvu knihy) nemá co dělat.
        string cleaned = value.Trim().TrimEnd('/', ':', ';').Trim();
        return string.IsNullOrWhiteSpace(cleaned) ? null : cleaned;
    }

    private static string? NormalizeToEan13(string rawIsbn)
    {
        // Ponecháme číslice a 'X' (kontrolní číslice ISBN-10), odstraníme jen pomlčky/mezery.
        string cleaned = new string(rawIsbn.Where(c => char.IsDigit(c) || c is 'X' or 'x').ToArray());

        if (cleaned.Length == 13 && (cleaned.StartsWith("978") || cleaned.StartsWith("979")))
        {
            return cleaned;
        }

        if (cleaned.Length == 10)
        {
            // Konverze staršího ISBN-10 na EAN-13 (prefix 978 + přepočet kontrolní číslice),
            // aby i starší tituly z národní bibliografie měly stejný formát klíče jako
            // Kosmas/Euromedia a šly s nimi případně spárovat.
            string core = cleaned[..9];
            if (!core.All(char.IsDigit)) return null;

            string twelve = "978" + core;
            int sum = 0;
            for (int i = 0; i < 12; i++)
            {
                int d = twelve[i] - '0';
                sum += (i % 2 == 0) ? d : d * 3;
            }
            int checkDigit = (10 - (sum % 10)) % 10;
            return twelve + checkDigit;
        }

        return null;
    }
}
