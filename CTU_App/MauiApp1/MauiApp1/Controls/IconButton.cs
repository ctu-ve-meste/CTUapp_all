using CtuApp.Services;
using Microsoft.Maui.Controls.Shapes;

namespace CtuApp.Controls;

/// <summary>Ikonové tlačítko s dotykovou plochou 48×48 dp a popiskem pro čtečky obrazovky.</summary>
public class IconButton : ContentView
{
    public static readonly BindableProperty IconProperty =
        BindableProperty.Create(nameof(Icon), typeof(Geometry), typeof(IconButton),
            propertyChanged: (b, _, n) => ((IconButton)b)._path.Data = (Geometry)n);

    public static readonly BindableProperty DescriptionProperty =
        BindableProperty.Create(nameof(Description), typeof(string), typeof(IconButton), "",
            propertyChanged: (b, _, n) => SemanticProperties.SetDescription((IconButton)b, (string)n));

    /// <summary>Barevný token ikony (Ink, InkMuted, AccentInk). Prázdné = OnAccent (na žluté).</summary>
    public static readonly BindableProperty ToneProperty =
        BindableProperty.Create(nameof(Tone), typeof(string), typeof(IconButton), "Ink",
            propertyChanged: (b, _, _) => ((IconButton)b).ApplyTone());

    public static readonly BindableProperty IsFilledProperty =
        BindableProperty.Create(nameof(IsFilled), typeof(bool), typeof(IconButton), false,
            propertyChanged: (b, _, _) => ((IconButton)b).ApplyTone());

    public Geometry? Icon { get => (Geometry?)GetValue(IconProperty); set => SetValue(IconProperty, value); }
    public string Description { get => (string)GetValue(DescriptionProperty); set => SetValue(DescriptionProperty, value); }
    public string Tone { get => (string)GetValue(ToneProperty); set => SetValue(ToneProperty, value); }
    /// <summary>Žlutý kruh s černou ikonou (primární akce).</summary>
    public bool IsFilled { get => (bool)GetValue(IsFilledProperty); set => SetValue(IsFilledProperty, value); }

    public event EventHandler? Clicked;

    private readonly Microsoft.Maui.Controls.Shapes.Path _path;
    private readonly Border _circle;

    public IconButton()
    {
        _path = new Microsoft.Maui.Controls.Shapes.Path { Style = (Style)Application.Current!.Resources["Icon"] };
        _circle = new Border
        {
            StrokeShape = new Ellipse(),
            StrokeThickness = 0,
            BackgroundColor = Colors.Transparent,
            WidthRequest = 48,
            HeightRequest = 48,
            Content = _path,
        };
        WidthRequest = 48;
        HeightRequest = 48;
        Content = _circle;
        AutomationProperties.SetIsInAccessibleTree(this, true);

        var tap = new TapGestureRecognizer();
        tap.Tapped += (_, _) => Clicked?.Invoke(this, EventArgs.Empty);
        GestureRecognizers.Add(tap);
        ApplyTone();
    }

    private void ApplyTone()
    {
        if (IsFilled)
        {
            _circle.BackgroundColor = Theme.Fixed("Accent");
            _circle.SetAppTheme<double>(Border.StrokeThicknessProperty, 1.5, 0);
            Theme.SetBrush(_circle, Border.StrokeProperty, "AccentEdge");
            _path.Stroke = new SolidColorBrush(Theme.Fixed("OnAccent"));
        }
        else
        {
            _circle.BackgroundColor = Colors.Transparent;
            _circle.StrokeThickness = 0;
            Theme.SetBrush(_path, Shape.StrokeProperty, string.IsNullOrEmpty(Tone) ? "Ink" : Tone);
        }
    }
}
