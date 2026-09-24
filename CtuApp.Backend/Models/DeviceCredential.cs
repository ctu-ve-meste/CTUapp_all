namespace CtuApp.Backend.Models;

public class DeviceCredential
{
    public int Id { get; set; }
    public string DeviceId { get; set; } = string.Empty;
    public string SecretHash { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
}
