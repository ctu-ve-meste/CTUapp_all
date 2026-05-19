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

    // Přidán automatický přepínač URL
#if DEBUG
    private const string BaseApiUrl = "http://192.168.0.241:5000/api";
#else
    private const string BaseApiUrl = "https://cvm.vzdyonline.cz/api";
#endif

    public string ImageUrl => $"{BaseApiUrl}/books/cover/{Ean}";

    public string DisplayCover
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(Ean))
            {
                return $"{BaseApiUrl}/books/cover/{Ean}";
            }
            return "no_cover.png";
        }
    }

    public string? Publisher { get; set; }
    public List<Author> Authors { get; set; } = new();

    public string AuthorNames => Authors != null && Authors.Any()
        ? string.Join(", ", Authors.Select(a => a.Name))
        : "Neznámý autor";
    public int StatusIndex { get; set; } = 0;
}

public class Author
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
}