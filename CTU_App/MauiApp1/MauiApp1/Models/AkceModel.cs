namespace CtuApp.Models;

public class AkceModel
{
#if DEBUG
    private const string BaseApiUrl = "http://192.168.0.57:5000";
#else
    private const string BaseApiUrl = "https://10.182.134.131:5000";
#endif
    public int Id { get; set; }
    public string Nazev { get; set; } = string.Empty;
    public string Popis { get; set; } = string.Empty;
    public string Obrazek { get; set; } = string.Empty;
    public string ObrazekUrl => string.IsNullOrWhiteSpace(Obrazek)
        ? "placeholder.png"
        : $"{BaseApiUrl}/api/Akce/image/{Obrazek}";
    public string WebUrl { get; set; } = string.Empty;
    public double Lat { get; set; }
    public double Lng { get; set; }
    public Location Pozice => new Location(Lat, Lng);
    public DateTime Datum { get; set; }
    public string Rocnik { get; set; } = string.Empty;
    public string Identifikator { get; set; } = string.Empty;
}