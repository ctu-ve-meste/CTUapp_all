using CtuApp.Services;

namespace CtuApp.Controls;

/// <summary>Prázdný stav: hřbety knih, titulek s tečkou, vysvětlení a volitelné tlačítko.</summary>
public class EmptyState : ContentView
{
    public static readonly BindableProperty TitleProperty =
        BindableProperty.Create(nameof(Title), typeof(string), typeof(EmptyState), "",
            propertyChanged: (b, _, _) => ((EmptyState)b).Update());
    public static readonly BindableProperty TextProperty =
        BindableProperty.Create(nameof(Text), typeof(string), typeof(EmptyState), "",
            propertyChanged: (b, _, _) => ((EmptyState)b).Update());
    public static readonly BindableProperty ButtonTextProperty =
        BindableProperty.Create(nameof(ButtonText), typeof(string), typeof(EmptyState), "",
            propertyChanged: (b, _, _) => ((EmptyState)b).Update());

    public string Title { get => (string)GetValue(TitleProperty); set => SetValue(TitleProperty, value); }
    public string Text { get => (string)GetValue(TextProperty); set => SetValue(TextProperty, value); }
    public string ButtonText { get => (string)GetValue(ButtonTextProperty); set => SetValue(ButtonTextProperty, value); }

    public event EventHandler? ButtonClicked;

    private readonly Label _title;
    private readonly Label _text;
    private readonly Button _button;

    public EmptyState()
    {
        var res = Application.Current!.Resources;
        var spines = new Label
        {
            Style = (Style)res["SpinesDecor"],
            Text = (string)res["SpinesSuffix"] + (string)res["SpinesSuffix"],
            FontSize = 28,
            HorizontalOptions = LayoutOptions.Center,
        };
        _title = new Label { Style = (Style)res["H3"], HorizontalTextAlignment = TextAlignment.Center };
        _text = new Label { Style = (Style)res["BodyMuted"], HorizontalTextAlignment = TextAlignment.Center };
        _button = new Button { Style = (Style)res["GhostButtonSmall"], HorizontalOptions = LayoutOptions.Center, Margin = new Thickness(0, 8, 0, 0) };
        _button.Clicked += (s, e) => ButtonClicked?.Invoke(this, e);

        Content = new VerticalStackLayout
        {
            Spacing = 10,
            Padding = new Thickness(8, 24),
            Children = { spines, _title, _text, _button },
        };
        Update();
    }

    private void Update()
    {
        var t = new FormattedString();
        t.Spans.Add(new Span { Text = Title, FontFamily = "BricolageBold", FontSize = _title.FontSize });
        var dot = new Span { Text = ".", FontFamily = "BricolageBold", FontSize = _title.FontSize };
        Theme.Set(dot, Span.TextColorProperty, "AccentInk");
        t.Spans.Add(dot);
        _title.FormattedText = t;
        _title.IsVisible = !string.IsNullOrEmpty(Title);
        _text.Text = Text;
        _text.IsVisible = !string.IsNullOrEmpty(Text);
        _button.Text = ButtonText;
        _button.IsVisible = !string.IsNullOrEmpty(ButtonText);
    }
}
