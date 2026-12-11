namespace CtuApp.Backend.Models;

/// <summary>
/// Jeden den v čtenářské historii zařízení: den, kdy uživatel četl („Čtu“), nebo den pokrytý kapkou.
/// Slouží k obnovení kalendáře po přeinstalaci a k řazení podle toho, kdy uživatel četl.
/// </summary>
public class ReadingDay
{
    public int Id { get; set; }
    public string DeviceId { get; set; } = string.Empty;
    /// <summary>Pražský den, uložený jako půlnoc UTC (stejně jako <see cref="UserStreak.lastReadDay"/>).</summary>
    public DateTime Day { get; set; }
    /// <summary>Kdy uživatel stiskl „Čtu“. Null u dnů dodaných zpětně z telefonu a u dnů pokrytých kapkou.</summary>
    public DateTime? ReadAt { get; set; }
    /// <summary>true = den pokrytý kapkou (nečetl).</summary>
    public bool Frozen { get; set; }
}
