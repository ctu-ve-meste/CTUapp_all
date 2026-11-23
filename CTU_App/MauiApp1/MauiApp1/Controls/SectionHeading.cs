using CtuApp.Services;

namespace CtuApp.Controls;

/// <summary>
/// Nadpis sekce podle SectionHeading.astro: akcentový kicker (uppercase, 0.18em) + hřbety „/|||/||/“
/// v barvě textu, pod ním titulek s tečkou v akcentu („Moje knihy.“).
/// </summary>
public class SectionHeading : ContentView
{
    public static readonly BindableProperty KickerProperty =
        BindableProperty.Create(nameof(Kicker), typeof(string), typeof(SectionHeading), "",
            propertyChanged: (b, _, _) => ((SectionHeading)b).Update());
    public static readonly BindableProperty TitleProperty =
        BindableProperty.Create(nameof(Title), typeof(string), typeof(SectionHeading), "",
            propertyChanged: (b, _, _) => ((SectionHeading)b).Update());
    public static readonly BindableProperty ShowSpinesProperty =
        BindableProperty.Create(nameof(ShowSpines), typeof(bool), typeof(SectionHeading), true,
            propertyChanged: (b, _, _) => ((SectionHeading)b).Update());
    public static readonly BindableProperty TitleSizeProperty =
        BindableProperty.Create(nameof(TitleSize), typeof(double), typeof(SectionHeading), 36d,
            propertyChanged: (b, _, n) => { var h = (SectionHeading)b; h._title.FontSize = (double)n; h.Update(); });

    public string Kicker { get => (string)GetValue(KickerProperty); set => SetValue(KickerProperty, value); }
    public string Title { get => (string)GetValue(TitleProperty); set => SetValue(TitleProperty, value); }
    public bool ShowSpines { get => (bool)GetValue(ShowSpinesProperty); set => SetValue(ShowSpinesProperty, value); }
    public double TitleSize { get => (double)GetValue(TitleSizeProperty); set => SetValue(TitleSizeProperty, value); }

    private readonly Label _kicker;
    private readonly Label _title;

    public SectionHeading()
    {
        _kicker = new Label { Style = (Style)Application.Current!.Resources["KickerAccent"], LineBreakMode = LineBreakMode.NoWrap };
        _title = new Label { Style = (Style)Application.Current.Resources["H1"], FontSize = TitleSize };
        SemanticProperties.SetHeadingLevel(_title, SemanticHeadingLevel.Level1);
        Content = new VerticalStackLayout { Spacing = 8, Children = { _kicker, _title } };
        Update();
    }

    private void Update()
    {
        _kicker.IsVisible = !string.IsNullOrEmpty(Kicker);
        var k = new FormattedString();
        k.Spans.Add(new Span { Text = Kicker.ToUpperInvariant(), FontFamily = "BricolageBold", FontSize = _kicker.FontSize, CharacterSpacing = _kicker.CharacterSpacing });
        if (ShowSpines)
        {
            // hřbety za štítkem jsou v barvě textu, ne v akcentu (.spines--doplnek)
            var spines = new Span { Text = "  " + (string)Application.Current!.Resources["SpinesSuffix"], CharacterSpacing = 0, FontFamily = "BricolageBold", FontSize = _kicker.FontSize };
            Theme.Set(spines, Span.TextColorProperty, "Ink");
            k.Spans.Add(spines);
        }
        _kicker.FormattedText = k;
        SemanticProperties.SetDescription(_kicker, Kicker);

        var t = new FormattedString();
        t.Spans.Add(new Span { Text = Title, FontFamily = "BricolageBold", FontSize = TitleSize });
        var dot = new Span { Text = ".", FontFamily = "BricolageBold", FontSize = TitleSize };
        Theme.Set(dot, Span.TextColorProperty, "AccentInk");
        t.Spans.Add(dot);
        _title.FormattedText = t;
        _title.IsVisible = !string.IsNullOrEmpty(Title);
        SemanticProperties.SetDescription(_title, Title);
    }
}
