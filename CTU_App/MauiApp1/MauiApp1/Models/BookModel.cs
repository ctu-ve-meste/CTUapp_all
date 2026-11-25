namespace CtuApp.Models;

public class Book
{
    public int Id { get; set; }
    public string? Ean { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }

    // Přidán automatický přepínač URL
#if DEBUG && !CTU_USE_PROD_API
    private const string BaseApiUrl = "http://192.168.0.57:5000/api";
#else
    private const string BaseApiUrl = "https://cvm.vzdyonline.cz/api";
#endif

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
        : CtuApp.Resources.Strings.AppResources.Common_UnknownAuthor;
    public int StatusIndex { get; set; } = 0;
}

public class Author
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
}