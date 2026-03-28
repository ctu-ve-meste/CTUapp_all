namespace CtuApp.Models;

public class GoogleBooksRoot
{
    public List<BookItem> Items {  get; set; }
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
}

public class ImageLinks
{
    public string Thumbnail { get; set; }
}