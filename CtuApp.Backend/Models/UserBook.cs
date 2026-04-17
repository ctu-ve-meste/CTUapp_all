namespace CtuApp.Backend.Models;

public class User_Book
{
    public int Id { get; set; }
    public string DeviceId { get; set; } = string.Empty;
    public int BookId { get; set; }
    // Navigační vlastnost pro Entity Framework, aby mohl dotáhnout data o knize [cite: 2026-02-15]
    public Book? Book { get; set; }
    public string Status { get; set; } = "TBR";
    public DateTime AddedAt { get; set; } = DateTime.UtcNow;
}