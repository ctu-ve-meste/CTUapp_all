namespace CtuApp.Backend.Models;

/// <summary>Kniha, kterou uživatel v Seznamce odmítl (swipe doleva). Slouží k tomu, aby se nenabízela znovu a snížila skóre autora a série.</summary>
public class DatingSkip
{
    public int Id { get; set; }
    public string DeviceId { get; set; } = string.Empty;
    public int BookId { get; set; }
    public DateTime SkippedAt { get; set; } = DateTime.UtcNow;
}
