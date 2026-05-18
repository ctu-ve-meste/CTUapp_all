namespace CtuApp.Backend.Models;

public class ReportedBook
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string DeviceId { get; set; } = string.Empty;
    public DateTime ReportedAt { get; set; } = DateTime.UtcNow;
    public bool IsResolved { get; set; } = false; 
}