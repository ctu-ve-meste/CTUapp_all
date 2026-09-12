using CtuApp.Backend.Models;

public class Book
{
    public int Id { get; set; }
    public string? Ean { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? ImageUrl { get; set; }
    public string? CoverSource { get; set; }
    public string? Publisher { get; set; }
    public string? Series { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    // PŘIDAT TENTO ŘÁDEK:
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<BookAuthor> BookAuthors { get; set; } = new List<BookAuthor>();
}