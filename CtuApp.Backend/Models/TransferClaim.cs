namespace CtuApp.Backend.Models;

/// <summary>
/// Krátká evidence dokončeného přenosu, aby nový telefon mohl přenos dokončit, když se odpověď ztratí.
/// Obsahuje jen otisky: opakování s týmž kódem projde pouze tehdy, když klient prokáže znalost
/// DeviceSecret, který si sám vygeneroval (samotný spotřebovaný kód nestačí). Maže se po vypršení.
/// </summary>
public class TransferClaim
{
    public int Id { get; set; }
    public string DeviceId { get; set; } = string.Empty;
    public string CodeHash { get; set; } = string.Empty;
    public DateTime ExpiresAt { get; set; }
}
