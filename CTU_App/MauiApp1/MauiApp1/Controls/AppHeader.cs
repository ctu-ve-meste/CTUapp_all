using Microsoft.Maui.Controls.Shapes;
using CtuApp.Resources.Strings;
namespace CtuApp.Controls;

/// <summary>
/// Hlavička obrazovky: vlevo logo „čtu“ (oficiální SVG z brand manuálu) nebo tlačítko Zpět,
/// vpravo nastavení (⚙) nebo vlastní akce. Výška 56 dp, bez stínu, oddělení jen prostorem.
/// </summary>
public class AppHeader : ContentView
{
    public static readonly BindableProperty ShowBackProperty =
        BindableProperty.Create(nameof(ShowBack), typeof(bool), typeof(AppHeader), false,
            propertyChanged: (b, _, _) => ((AppHeader)b).Rebuild());

    public static readonly BindableProperty ShowSettingsProperty =
        BindableProperty.Create(nameof(ShowSettings), typeof(bool), typeof(AppHeader), true,
            propertyChanged: (b, _, _) => ((AppHeader)b).Rebuild());

    public static readonly BindableProperty TrailingProperty =
        BindableProperty.Create(nameof(Trailing), typeof(View), typeof(AppHeader),
            propertyChanged: (b, _, _) => ((AppHeader)b).Rebuild());

    public bool ShowBack { get => (bool)GetValue(ShowBackProperty); set => SetValue(ShowBackProperty, value); }
    public bool ShowSettings { get => (bool)GetValue(ShowSettingsProperty); set => SetValue(ShowSettingsProperty, value); }
    /// <summary>Vlastní akce vpravo (nahrazuje ⚙ jen pokud ShowSettings=false; jinak se přidá vedle).</summary>
    public View? Trailing { get => (View?)GetValue(TrailingProperty); set => SetValue(TrailingProperty, value); }

    /// <summary>Pokud má obsluhu, zavolá se místo výchozího Navigation.PopAsync().</summary>
    public event EventHandler? BackRequested;

    private static bool _openingSettings;

    public AppHeader()
    {
        Padding = new Thickness(12, 4, 8, 0);
        Rebuild();
    }

    private void Rebuild()
    {
        var grid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitionCollection(
                new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto)),
            HeightRequest = 56,
        };

        View leading;
        if (ShowBack)
        {
            var back = new IconButton
            {
                Icon = (Geometry)Application.Current!.Resources["IcBack"],
                Description = AppResources.Common_Back,
                AutomationId = "HeaderBack",
                HorizontalOptions = LayoutOptions.Start,
            };
            back.Clicked += OnBack;
            leading = back;
        }
        else
        {
            var logo = new Image
            {
                HeightRequest = 26,
                Aspect = Aspect.AspectFit,
                HorizontalOptions = LayoutOptions.Start,
                VerticalOptions = LayoutOptions.Center,
                Margin = new Thickness(8, 0, 0, 0),
            };
            logo.SetAppTheme<ImageSource>(Image.SourceProperty, "logo_ctu_black.png", "logo_ctu_white.png");
            SemanticProperties.SetDescription(logo, AppResources.Common_AppName);
            leading = logo;
        }
        grid.Add(leading, 0, 0);

        var trailing = new HorizontalStackLayout { Spacing = 0, HorizontalOptions = LayoutOptions.End };
        if (Trailing != null)
        {
            if (Trailing.Parent is Layout previous) previous.Remove(Trailing);
            trailing.Add(Trailing);
        }
        if (ShowSettings)
        {
            var settings = new IconButton
            {
                Icon = (Geometry)Application.Current!.Resources["IcSettings"],
                Description = AppResources.Common_Settings,
                AutomationId = "HeaderSettings",
            };
            settings.Clicked += OnSettings;
            trailing.Add(settings);
        }
        grid.Add(trailing, 1, 0);
        Content = grid;
    }

    private async void OnBack(object? sender, EventArgs e)
    {
        if (BackRequested != null) { BackRequested(this, EventArgs.Empty); return; }
        var nav = (Shell.Current?.Navigation) ?? Navigation;
        if (nav.NavigationStack.Count > 1) await nav.PopAsync();
    }

    private static async void OnSettings(object? sender, EventArgs e)
    {
        if (_openingSettings || Shell.Current is null) return;
        _openingSettings = true;
        try { await Shell.Current.GoToAsync("nastaveni"); }
        finally { _openingSettings = false; }
    }
}
