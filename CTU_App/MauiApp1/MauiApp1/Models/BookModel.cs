namespace CtuApp.Models;

public class Book
{
    public int Id { get; set; }
    public string? Ean { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string DisplayDescription => string.IsNullOrWhiteSpace(Description)
    ? "Bez popisu"
    : Description;
    public string ImageUrl => $"http://192.168.0.241:5000/api/books/cover/{Ean}";
    public string DisplayCover
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(Ean))
            {
                // Přesměruje stahování obrázku na tvůj backend, který blokace Kosmasu/Euromedie umí obejít.
                // Pro emulátor:
                return $"http://192.168.0.241:5000/api/books/cover/{Ean}";

                // Pro fyzický mobil / produkci později použiješ reálnou doménu:
                // return $"https://tvoje-domena.cz/api/books/cover/{Ean}";
            }

            return "no_cover.png";
        }
    }

    public string? Publisher { get; set; }
    public List<Author> Authors { get; set; } = new();

    public string AuthorNames => Authors != null && Authors.Any()
        ? string.Join(", ", Authors.Select(a => a.Name))
        : "Neznámý autor";
    public int StatusIndex { get; set; } = 0; // Default: Chci si přečíst
}

public class Author
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
}