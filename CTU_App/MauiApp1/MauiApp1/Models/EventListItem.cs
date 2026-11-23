namespace CtuApp;

/// <summary>Položka seznamu akcí (MapPage, režim Seznam).</summary>
public class EventListItem
{
    public Models.AkceModel Akce { get; init; } = null!;
    public string Title { get; init; } = string.Empty;
    public string Tag { get; init; } = string.Empty;
    public Brush DotColor { get; init; } = Brush.Transparent;
    public string DateText { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
    public bool HasStatus => !string.IsNullOrEmpty(Status);
}
