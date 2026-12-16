namespace CtuApp.Backend.Models;

public class Akce
{
#if DEBUG
    private const string BaseApiUrl = "http://192.168.0.241:5000";
#else
    private const string BaseApiUrl = "https://cvm.vzdyonline.cz";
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
    public DateTime Datum { get; set; }
    public string Rocnik { get; set; } = string.Empty;
    public string Identifikator { get; set; } = string.Empty;

    // Údaje z webu (akce.json). Všechno nullable: null = neznámé, nikdy ne „nula“ / „zdarma“.
    /// <summary>Adresa akce na webu (/akce/{Slug}/), klíč pro import z webu.</summary>
    public string? Slug { get; set; }
    /// <summary>true = vhodné pro děti, false = ne, null = tým zatím neuvedl.</summary>
    public bool? ProDeti { get; set; }
    /// <summary>true = zdarma, false = placené, null = neznámé (starší akce bez protějšku na webu).</summary>
    public bool? Zdarma { get; set; }
    /// <summary>Text vstupného, např. „symbolické 50 Kč“. Vyplněný jen u placených akcí.</summary>
    public string? Vstupne { get; set; }
    public string? ProKoho { get; set; }
    public bool? ProDospele { get; set; }
}