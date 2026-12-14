namespace CtuApp.Backend.Models;

public class DeviceCredential
{
    public int Id { get; set; }
    public string DeviceId { get; set; } = string.Empty;
    public string SecretHash { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }

    /// <summary>Náhodná verze relace. Je v každém uživatelském JWT (claim "sv"); změna (přenos, nové založení identity) zneplatní všechny dříve vydané tokeny.</summary>
    public string SessionVersion { get; set; } = string.Empty;
}
