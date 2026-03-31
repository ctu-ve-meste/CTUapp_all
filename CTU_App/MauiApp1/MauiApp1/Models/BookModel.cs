namespace CtuApp.Models;

public class GoogleBooksRoot
{
    public List<BookItem> Items { get; set; }
}

public class BookItem
{
    public VolumeInfo VolumeInfo { get; set; }
}

public class VolumeInfo
{
    public string Title { get; set; }
    public List<string> Authors { get; set; }
    public string Description { get; set; }
    public ImageLinks ImageLinks { get; set; }
    public int PageCount { get; set; }
    public List<IndustryIdentifier> IndustryIdentifiers { get; set; }
    public string Language { get; set; }
    public string Publisher { get; set; }       // potřebné pro HasCzechPublisher()
}

public class ImageLinks
{
    public string Thumbnail { get; set; }
}

public class IndustryIdentifier
{
    public string Type { get; set; }
    public string Identifier { get; set; }
}