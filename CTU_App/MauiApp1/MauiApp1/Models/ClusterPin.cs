using Microsoft.Maui.Controls.Maps;

namespace CtuApp;

// Reprezentuje shluk více akcí sloučených do jednoho pinu při oddálení mapy.
// Location je vážený průměr (centroid) pozic akcí ve shluku, Count jde na marker jako číslo.
public class ClusterPin : Pin
{
    public int Count { get; set; }
    public List<Pin> SourcePins { get; set; } = new();
}
