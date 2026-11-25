using Microsoft.Maui.Controls.Shapes;
using CtuApp.Resources.Strings;
namespace CtuApp.Controls;

/// <summary>
/// Jednorázový tutoriál přes celou obrazovku (včetně spodní lišty). Vždy tmavý závoj
/// s bílým textem a žlutým tlačítkem „Rozumím“. Stránka řídí IsVisible a reaguje na Dismissed
/// (stejné obsluhy a Preferences klíče HasSeen*Tutorial jako dřív).
/// </summary>
public class TutorialOverlay : ContentView
{
    public static readonly BindableProperty IconProperty =
        BindableProperty.Create(nameof(Icon), typeof(Geometry), typeof(TutorialOverlay),
            propertyChanged: (b, _, n) => { var t = (TutorialOverlay)b; t._icon.Data = (Geometry)n; t._iconHost.IsVisible = n != null; });
    public static readonly BindableProperty KickerProperty =
        BindableProperty.Create(nameof(Kicker), typeof(string), typeof(TutorialOverlay), "",
            propertyChanged: (b, _, n) => { var t = (TutorialOverlay)b; t._kicker.Text = (string)n; t._kicker.IsVisible = !string.IsNullOrEmpty((string)n); });
    public static readonly BindableProperty TitleProperty =
        BindableProperty.Create(nameof(Title), typeof(string), typeof(TutorialOverlay), "",
            propertyChanged: (b, _, _) => ((TutorialOverlay)b).UpdateTitle());
    public static readonly BindableProperty TextProperty =
        BindableProperty.Create(nameof(Text), typeof(string), typeof(TutorialOverlay), "",
            propertyChanged: (b, _, n) => ((TutorialOverlay)b)._text.Text = (string)n);
    public static readonly BindableProperty NoteProperty =
        BindableProperty.Create(nameof(Note), typeof(string), typeof(TutorialOverlay), "",
            propertyChanged: (b, _, n) => { var t = (TutorialOverlay)b; t._note.Text = (string)n; t._note.IsVisible = !string.IsNullOrEmpty((string)n); });
    public static readonly BindableProperty ExtraProperty =
        BindableProperty.Create(nameof(Extra), typeof(View), typeof(TutorialOverlay),
            propertyChanged: (b, _, n) => ((TutorialOverlay)b)._extra.Content = (View?)n);

    public Geometry? Icon { get => (Geometry?)GetValue(IconProperty); set => SetValue(IconProperty, value); }
    public string Kicker { get => (string)GetValue(KickerProperty); set => SetValue(KickerProperty, value); }
    public string Title { get => (string)GetValue(TitleProperty); set => SetValue(TitleProperty, value); }
    public string Text { get => (string)GetValue(TextProperty); set => SetValue(TextProperty, value); }
    public string Note { get => (string)GetValue(NoteProperty); set => SetValue(NoteProperty, value); }
    /// <summary>Volitelný obsah mezi textem a tlačítkem (např. šipky gest v Seznamce).</summary>
    public View? Extra { get => (View?)GetValue(ExtraProperty); set => SetValue(ExtraProperty, value); }

    public event EventHandler? Dismissed;

    private readonly Microsoft.Maui.Controls.Shapes.Path _icon;
    private readonly Border _iconHost;
    private readonly Label _kicker, _title, _text, _note;
    private readonly ContentView _extra;

    public TutorialOverlay()
    {
        var res = Application.Current!.Resources;
        var white = (Color)res["White"];
        var accent = (Color)res["Accent"];

        IsVisible = false;
        BackgroundColor = (Color)res["Scrim"];

        _icon = new Microsoft.Maui.Controls.Shapes.Path { Style = (Style)res["Icon"], Stroke = new SolidColorBrush((Color)res["OnAccent"]) };
        _iconHost = new Border
        {
            WidthRequest = 72, HeightRequest = 72,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.Ellipse(),
            StrokeThickness = 0,
            BackgroundColor = accent,
            HorizontalOptions = LayoutOptions.Start,
            Content = _icon,
            IsVisible = false,
        };
        _icon.Aspect = Stretch.Uniform;
        _icon.WidthRequest = 30;
        _icon.HeightRequest = 30;
        _icon.StrokeThickness = 2.4;

        _kicker = new Label { Style = (Style)res["Kicker"], TextColor = accent, IsVisible = false };
        _title = new Label { Style = (Style)res["H1"], TextColor = white };
        _text = new Label { Style = (Style)res["Lead"], TextColor = white };
        _note = new Label { Style = (Style)res["Small"], FontFamily = "MerriweatherItalic", TextColor = (Color)res["InkMutedDark"], IsVisible = false };
        _extra = new ContentView();

        var ok = new Button { Text = AppResources.Common_TutorialDismiss, AutomationId = "TutorialDismiss", HorizontalOptions = LayoutOptions.Fill, Margin = new Thickness(0, 16, 0, 0) };
        ok.Clicked += (_, _) => Dismissed?.Invoke(this, EventArgs.Empty);

        Content = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Spacing = 16,
                Padding = new Thickness(28, 48),
                VerticalOptions = LayoutOptions.Center,
                Children = { _iconHost, _kicker, _title, _text, _note, _extra, ok },
            },
        };
        // závoj zachytí doteky, aby nešlo omylem ovládat obsah pod ním
        GestureRecognizers.Add(new TapGestureRecognizer());
    }

    private void UpdateTitle()
    {
        var t = new FormattedString();
        t.Spans.Add(new Span { Text = Title, FontFamily = "BricolageBold", FontSize = _title.FontSize });
        t.Spans.Add(new Span { Text = ".", FontFamily = "BricolageBold", FontSize = _title.FontSize, TextColor = (Color)Application.Current!.Resources["Accent"] });
        _title.FormattedText = t;
    }
}
