namespace CtuApp.Backend.Models;

/// <summary>
/// Jednorázový kód pro přenos identity na nový telefon. Ukládá se jen otisk (SHA-256), ne samotný kód.
/// </summary>
public class TransferCode
{
    public int Id { get; set; }
    public string DeviceId { get; set; } = string.Empty;
    public string CodeHash { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime ExpiresAt { get; set; }
    public DateTime? UsedAt { get; set; }
}
