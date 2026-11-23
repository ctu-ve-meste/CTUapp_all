namespace CtuApp.Services;

/// <summary>
/// Přístup k barevným tokenům z Colors.xaml pro UI stavěné v C#.
/// Tokeny jsou páry "{Key}Light" / "{Key}Dark" (např. Ink, Card, Line, AccentInk).
/// Set(...) používá AppThemeBinding, takže se prvek přebarví sám při změně motivu.
/// </summary>
public static class Theme
{
    public static bool IsDark => Application.Current?.RequestedTheme == AppTheme.Dark;

    /// <summary>Barva tokenu pro aktuální motiv (např. Theme.Get("Ink")).</summary>
    public static Color Get(string key) => Res(key + (IsDark ? "Dark" : "Light"));

    /// <summary>Barva bez varianty motivu (Accent, OnAccent, Scrim, Rocnik0..4).</summary>
    public static Color Fixed(string key) => Res(key);

    /// <summary>Naváže vlastnost na token s automatickou změnou při přepnutí motivu.</summary>
    public static void Set(BindableObject target, BindableProperty property, string key) =>
        target.SetAppThemeColor(property, Res(key + "Light"), Res(key + "Dark"));

    /// <summary>Totéž pro vlastnosti typu Brush (Stroke, Fill, Background).</summary>
    public static void SetBrush(BindableObject target, BindableProperty property, string key) =>
        target.SetAppTheme<Brush>(property, new SolidColorBrush(Res(key + "Light")), new SolidColorBrush(Res(key + "Dark")));

    /// <summary>Barva ročníku (1–4), jinak neutrální šedá.</summary>
    public static Color Rocnik(string? rocnik) =>
        rocnik is "1" or "2" or "3" or "4" ? Res("Rocnik" + rocnik) : Res("Rocnik0");

    private static Color Res(string key) =>
        Application.Current!.Resources.TryGetValue(key, out var v) && v is Color c
            ? c
            : throw new KeyNotFoundException($"Color token '{key}' not found in Colors.xaml");
}
