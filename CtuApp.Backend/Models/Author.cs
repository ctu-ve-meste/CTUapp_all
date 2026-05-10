using System.Text.Json.Serialization;

namespace CtuApp.Backend.Models;

public class Author
{
    public int Id { get; set; }
    public string? EuromediaId { get; set; } // Přidáno pro párování
    public string Name { get; set; } = string.Empty;

    [JsonIgnore]
    public ICollection<BookAuthor> BookAuthors { get; set; } = new List<BookAuthor>();
}