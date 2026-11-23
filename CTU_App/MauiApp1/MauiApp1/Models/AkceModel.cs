namespace CtuApp.Models;

public class AkceModel
{
#if DEBUG && !CTU_USE_PROD_API
    private const string BaseApiUrl = "http://192.168.0.57:5000";
#else
    private const string BaseApiUrl = "https://cvm.vzdyonline.cz";
#endif
    public int Id { get; set; }
    public string Nazev { get; set; } = string.Empty;
    public string Popis { get; set; } = string.Empty;
    public string Obrazek { get; set; } = string.Empty;
    public string ObrazekUrl
    {
        get
        {
            if (string.IsNullOrWhiteSpace(Obrazek))
                return "placeholder.png";

            if (Uri.TryCreate(Obrazek, UriKind.Absolute, out var uri) &&
                (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
                return uri.ToString();

            return $"{BaseApiUrl}/api/Akce/image/{Obrazek}";
        }
    }
    public string WebUrl { get; set; } = string.Empty;
    public double Lat { get; set; }
    public double Lng { get; set; }
    public Location Pozice => new Location(Lat, Lng);
    public DateTime Datum { get; set; }
    public string Rocnik { get; set; } = string.Empty;
    public string Identifikator { get; set; } = string.Empty;
}