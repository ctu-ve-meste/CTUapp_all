namespace CtuApp.Backend.Models;

public class Akce
{
    public string Nazev { get; set; } = string.Empty;
    public string Popis { get; set; } = string.Empty;
    public string Obrazek { get; set; } = string.Empty;
    public string WebUrl { get; set; } = string.Empty;
    public double Lat { get; set; }
    public double Lng { get; set; }
    public DateTime Datum { get; set; }
    public string Rocnik { get; set; } = string.Empty;
}