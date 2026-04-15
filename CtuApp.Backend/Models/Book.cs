using System.Globalization;

namespace CtuApp.Backend.Models;

public class Book
{
    public int Id { get; set; }
    public string? Ean { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? ImageUrl { get; set; } // Tady budeme mít finální URL obálky
    public string? Publisher { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<Author> Authors { get; set; } = new List<Author>();
}