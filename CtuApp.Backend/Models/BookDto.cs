namespace CtuApp.Backend.Models;

public class BookDto
{
    public int Id { get; set; }
    public string? Ean { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? ImageUrl { get; set; }
    public string? Publisher { get; set; }
    public string? Series { get; set; }
    public List<AuthorDto> Authors { get; set; } = new();
    public int StatusIndex { get; set; }
    /// <summary>Jen v seznamu poličky: kdy byla kniha přidána / začata / dočtena (UTC).</summary>
    public DateTime? AddedAt { get; set; }
    public DateTime? StartedAt { get; set; }
    public DateTime? FinishedAt { get; set; }
}

public class AuthorDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
}