namespace CtuApp.Backend.Models;

public enum BookStatus
{
    ChciCist = 0,
    PraveCtu = 1,
    Precteno = 2
}

public class User_Book
{
    public int Id { get; set; }
    public string DeviceId { get; set; } = string.Empty;
    public int BookId { get; set; }
    // Navigační vlastnost pro Entity Framework, aby mohl dotáhnout data o knize
    public Book? Book { get; set; }
    public DateTime AddedAt { get; set; } = DateTime.UtcNow;

    // ZMĚNA: Status je nyní string, aby odpovídal DB typu "text"
    public string Status { get; set; } = BookStatus.ChciCist.ToString();

    /// <summary>Kdy uživatel poprvé přepnul knihu na „Právě čtu“ (null = neznámo / starší záznam).</summary>
    public DateTime? StartedAt { get; set; }

    /// <summary>Kdy uživatel knihu označil jako přečtenou. Při návratu na jiný stav se maže.</summary>
    public DateTime? FinishedAt { get; set; }
}

public class StatusUpdateDto
{
    public int StatusIndex { get; set; }
}