using Microsoft.Maui.Controls.Internals;
using Microsoft.Maui.Devices.Sensors;
using Microsoft.Maui.Devices;
namespace CtuApp; // Ujisti se, že namespace sedí

[Preserve(AllMembers = true)] // Tohle řekne Linkeru: "Tuhle třídu mi nesmaž!"
public class Akce
{
    public int Id { get; set; }
    public string Nazev { get; set; } = string.Empty;
    public string Popis { get; set; } = string.Empty;

    // Zde bude uloženo jen to ID z Disku (např. "1_j-10X...")
    public string Obrazek { get; set; } = string.Empty;

    // Tuto vlastnost naplní API už hotovým odkazem
    public string ObrazekUrl => $"https://drive.google.com/uc?export=view&id={Obrazek}";
    public string WebUrl { get; set; } = string.Empty;
    public double Lat { get; set; }
    public double Lng { get; set; }
    public Location Pozice => new Location(Lat, Lng);
    public DateTime Datum { get; set; }
    public string Rocnik { get; set; } = string.Empty;
}