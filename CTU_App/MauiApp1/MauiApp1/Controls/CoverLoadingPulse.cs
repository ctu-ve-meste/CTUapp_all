namespace CtuApp.Controls;

/// <summary>
/// Připojená vlastnost obálky (Image): dokud se obálka načítá, zástupný štítek „/||/“ pod ní jemně pulzuje
/// průhledností; po načtení se animace zastaví (obálka štítek překryje). Žádná trvalá smyčka v každé kartě –
/// animace běží jen během Image.IsLoading.
/// XAML (štítek je v XAML před obrázkem, odkaz tedy míří zpět):
/// <c>&lt;Image controls:CoverLoadingPulse.Placeholder="{x:Reference CoverPlaceholder}" … /&gt;</c>,
/// C#: <c>CoverLoadingPulse.SetPlaceholder(image, label)</c>.
/// </summary>
public static class CoverLoadingPulse
{
    private const string AnimationName = "CoverPulse";
    private const uint CycleMs = 900;

    public static readonly BindableProperty PlaceholderProperty =
        BindableProperty.CreateAttached("Placeholder", typeof(VisualElement), typeof(CoverLoadingPulse), null,
            propertyChanged: OnPlaceholderChanged);

    public static VisualElement? GetPlaceholder(BindableObject image) => (VisualElement?)image.GetValue(PlaceholderProperty);
    public static void SetPlaceholder(BindableObject image, VisualElement? value) => image.SetValue(PlaceholderProperty, value);

    private static void OnPlaceholderChanged(BindableObject bindable, object? oldValue, object? newValue)
    {
        if (bindable is not Image image) return;

        image.PropertyChanged -= OnImagePropertyChanged;
        if (oldValue is VisualElement oldPlaceholder) Stop(oldPlaceholder);
        if (newValue is not VisualElement) return;

        image.PropertyChanged += OnImagePropertyChanged;
        Update(image);
    }

    private static void OnImagePropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(Image.IsLoading) && sender is Image image)
            Update(image);
    }

    private static void Update(Image image)
    {
        var placeholder = GetPlaceholder(image);
        if (placeholder == null) return;
        if (image.IsLoading) Start(placeholder, image);
        else Stop(placeholder);
    }

    private static void Start(VisualElement placeholder, Image image)
    {
        if (placeholder.AnimationIsRunning(AnimationName)) return;
        var pulse = new Animation
        {
            { 0, 0.5, new Animation(v => placeholder.Opacity = v, 1, 0.35) },
            { 0.5, 1, new Animation(v => placeholder.Opacity = v, 0.35, 1) },
        };
        pulse.Commit(placeholder, AnimationName, length: CycleMs, easing: Easing.SinInOut,
            repeat: () => image.IsLoading);
    }

    private static void Stop(VisualElement placeholder)
    {
        placeholder.AbortAnimation(AnimationName);
        placeholder.Opacity = 1;
    }
}
