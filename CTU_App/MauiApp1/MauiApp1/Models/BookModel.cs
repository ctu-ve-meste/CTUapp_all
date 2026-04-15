namespace CtuApp.Models;

public class Book
{
    public int Id { get; set; }
    public string? Ean { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }

    // ZMĚNA TADY: Tato vlastnost teď bude vždy směřovat na tvůj server
    public string ImageUrl => $"http://192.168.0.241:5000/api/books/cover/{Ean}";

    public string? Publisher { get; set; }
    public List<Author> Authors { get; set; } = new();

    public string AuthorNames => Authors != null && Authors.Any()
        ? string.Join(", ", Authors.Select(a => a.Name))
        : "Neznámý autor";
}

public class Author
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
}