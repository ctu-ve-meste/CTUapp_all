using CtuApp.Services;
using Microsoft.Maui.Controls.Shapes;
using CtuApp.Resources.Strings;

namespace CtuApp.Controls;

/// <summary>
/// Pilulka/chip podle filtrů webu (akce/index.astro): obrys 1,5 dp v barvě dekoru,
/// vybraný = žlutá výplň s černým textem (ve světlém motivu s černou linkou).
/// Volitelná barevná tečka (ročník). Tapped nese CommandParameter jako TappedEventArgs.Parameter,
/// takže na něj lze napojit původní obsluhy TapGestureRecognizer.
/// </summary>
public class ChipButton : ContentView
{
    public static readonly BindableProperty TextProperty =
        BindableProperty.Create(nameof(Text), typeof(string), typeof(ChipButton), "",
            propertyChanged: (b, _, n) => { var c = (ChipButton)b; c._label.Text = (string)n; SemanticProperties.SetDescription(c, (string)n); });
    public static readonly BindableProperty IsSelectedProperty =
        BindableProperty.Create(nameof(IsSelected), typeof(bool), typeof(ChipButton), false,
            propertyChanged: (b, _, _) => ((ChipButton)b).UpdateVisuals());
    public static readonly BindableProperty DotColorProperty =
        BindableProperty.Create(nameof(DotColor), typeof(Color), typeof(ChipButton),
            propertyChanged: (b, _, _) => ((ChipButton)b).UpdateVisuals());
    public static readonly BindableProperty CommandParameterProperty =
        BindableProperty.Create(nameof(CommandParameter), typeof(object), typeof(ChipButton));

    public string Text { get => (string)GetValue(TextProperty); set => SetValue(TextProperty, value); }
    public bool IsSelected { get => (bool)GetValue(IsSelectedProperty); set => SetValue(IsSelectedProperty, value); }
    public Color? DotColor { get => (Color?)GetValue(DotColorProperty); set => SetValue(DotColorProperty, value); }
    public object? CommandParameter { get => GetValue(CommandParameterProperty); set => SetValue(CommandParameterProperty, value); }

    public event EventHandler<TappedEventArgs>? Tapped;

    private readonly Border _border;
    private readonly Label _label;
    private readonly Ellipse _dot;

    public ChipButton()
    {
        _label = new Label
        {
            FontFamily = "BricolageBold",
            FontSize = 14,
            VerticalOptions = LayoutOptions.Center,
            LineBreakMode = LineBreakMode.NoWrap,
        };
        _dot = new Ellipse { WidthRequest = 12, HeightRequest = 12, VerticalOptions = LayoutOptions.Center, IsVisible = false };
        _border = new Border
        {
            StrokeShape = new RoundRectangle { CornerRadius = 20 },
            HeightRequest = 40,
            Padding = new Thickness(16, 0),
            Content = new HorizontalStackLayout { Spacing = 8, HorizontalOptions = LayoutOptions.Center, Children = { _dot, _label } },
        };
        // dotyková plocha 48 dp při vizuální výšce 40 dp
        Padding = new Thickness(0, 4);
        Content = _border;
        AutomationProperties.SetIsInAccessibleTree(this, true);

        var tap = new TapGestureRecognizer();
        tap.Tapped += (_, _) => Tapped?.Invoke(this, new TappedEventArgs(CommandParameter));
        GestureRecognizers.Add(tap);
        UpdateVisuals();
    }

    private void UpdateVisuals()
    {
        _dot.IsVisible = DotColor != null;
        if (DotColor != null)
        {
            _dot.Fill = new SolidColorBrush(DotColor);
            // tečka na žluté výplni dostane tenký černý obrys, aby žlutá tečka nesplynula
            _dot.Stroke = new SolidColorBrush(Theme.Fixed("Black"));
            _dot.StrokeThickness = IsSelected ? 1.5 : 0;
        }

        if (IsSelected)
        {
            _border.BackgroundColor = Theme.Fixed("Accent");
            Theme.SetBrush(_border, Border.StrokeProperty, "AccentEdge");
            _border.SetAppTheme<double>(Border.StrokeThicknessProperty, 1.5, 1.5);
            _label.TextColor = Theme.Fixed("OnAccent");
        }
        else
        {
            _border.BackgroundColor = Colors.Transparent;
            Theme.SetBrush(_border, Border.StrokeProperty, "Decor");
            _border.SetAppTheme<double>(Border.StrokeThicknessProperty, 1.5, 1.5);
            Theme.Set(_label, Label.TextColorProperty, "Ink");
        }
        SemanticProperties.SetHint(this, IsSelected ? AppResources.Common_Selected : "");
    }
}
