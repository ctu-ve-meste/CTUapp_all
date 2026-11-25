using CtuApp.Services;
using Microsoft.Maui.Controls.Shapes;
using CtuApp.Resources.Strings;

namespace CtuApp.Controls;

/// <summary>
/// Spodní navigace: 4 záložky s ikonou a popiskem. Aktivní položka má žlutou pilulku
/// za ikonou (výplň akcentu, černá ikona: pravidlo webu „text na žluté vždy černý“).
/// </summary>
public class BottomTabBar : ContentView
{
    private static readonly (string Route, string Label, string Icon)[] Tabs =
    [
        ("//Denik", AppResources.Tab_Diary, "IcDiary"),
        ("//Policka", AppResources.Tab_Shelf, "IcShelf"),
        ("//Seznamka", AppResources.Tab_Dating, "IcHeart"),
        ("//Akce", AppResources.Tab_Events, "IcPin"),
    ];

    public static readonly BindableProperty ActiveTabProperty =
        BindableProperty.Create(nameof(ActiveTab), typeof(int), typeof(BottomTabBar), -1,
            propertyChanged: (b, _, _) => ((BottomTabBar)b).UpdateVisuals());

    public int ActiveTab
    {
        get => (int)GetValue(ActiveTabProperty);
        set => SetValue(ActiveTabProperty, value);
    }

    private readonly List<(Border Pill, Microsoft.Maui.Controls.Shapes.Path Icon, Label Text)> _items = [];
    private bool _navigating;

    public BottomTabBar()
    {
        var grid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitionCollection(
                new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Star),
                new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Star)),
            RowDefinitions = new RowDefinitionCollection(new RowDefinition(1), new RowDefinition(GridLength.Auto)),
        };
        Theme.Set(grid, Grid.BackgroundColorProperty, "Bg");

        var line = new BoxView { HeightRequest = 1 };
        Theme.Set(line, BoxView.ColorProperty, "Line");
        grid.Add(line, 0, 0);
        Grid.SetColumnSpan(line, 4);

        for (int i = 0; i < Tabs.Length; i++)
        {
            var (route, text, iconKey) = Tabs[i];

            var icon = new Microsoft.Maui.Controls.Shapes.Path
            {
                Data = (Geometry)Application.Current!.Resources[iconKey],
                Style = (Style)Application.Current.Resources["Icon"],
            };
            var pill = new Border
            {
                WidthRequest = 56,
                HeightRequest = 30,
                StrokeThickness = 0,
                StrokeShape = new RoundRectangle { CornerRadius = 15 },
                Content = icon,
                HorizontalOptions = LayoutOptions.Center,
            };
            var label = new Label
            {
                Text = text,
                FontFamily = "BricolageBold",
                FontSize = 12,
                HorizontalOptions = LayoutOptions.Center,
            };

            var item = new VerticalStackLayout
            {
                Spacing = 4,
                Padding = new Thickness(0, 8, 0, 8),
                Children = { pill, label },
            };
            AutomationProperties.SetIsInAccessibleTree(item, true);
            SemanticProperties.SetDescription(item, text);
            item.AutomationId = "Tab_" + text;

            int index = i;
            var tap = new TapGestureRecognizer();
            tap.Tapped += async (_, _) => await NavigateAsync(index, route);
            item.GestureRecognizers.Add(tap);

            grid.Add(item, i, 1);
            _items.Add((pill, icon, label));
        }

        Content = grid;
        UpdateVisuals();
    }

    private async Task NavigateAsync(int index, string route)
    {
        if (index == ActiveTab || _navigating || Shell.Current is null) return;
        _navigating = true;
        try { await Shell.Current.GoToAsync(route); }
        finally { _navigating = false; }
    }

    private void UpdateVisuals()
    {
        for (int i = 0; i < _items.Count; i++)
        {
            var (pill, icon, label) = _items[i];
            bool active = i == ActiveTab;
            pill.BackgroundColor = active ? Theme.Fixed("Accent") : Colors.Transparent;
            if (active)
                icon.Stroke = new SolidColorBrush(Theme.Fixed("OnAccent"));
            else
                Theme.SetBrush(icon, Microsoft.Maui.Controls.Shapes.Shape.StrokeProperty, "InkMuted");
            Theme.Set(label, Label.TextColorProperty, active ? "Ink" : "InkMuted");
        }
    }
}
