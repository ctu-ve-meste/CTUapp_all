namespace CtuApp.Controls;

/// <summary>
/// Připojená vlastnost obálky (Image): dokud se obálka načítá, zástupný štítek „/||/“ pod ní jemně pulzuje
/// průhledností; po načtení se animace zastaví (obálka štítek překryje). Žádná trvalá smyčka v každé kartě –
/// animace běží jen během Image.IsLoading.
/// XAML (štítek je v XAML před obrázkem, odkaz tedy míří zpět):
/// <c>&lt;Image controls:CoverLoadingPulse.Placeholder="{x:Reference CoverPlaceholder}" … /&gt;</c>,
/// C#: <c>CoverLoadingPulse.SetPlaceholder(image, label)</c>.
/// Volitelně <c>FailedLabel</c>: prvek (text „Obálka není k dispozici“), který se ukáže, když načítání skončí
/// a obrázek se nepodařilo zobrazit (server obálku nevrátil).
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

    public static readonly BindableProperty FailedLabelProperty =
        BindableProperty.CreateAttached("FailedLabel", typeof(VisualElement), typeof(CoverLoadingPulse), null,
            propertyChanged: (b, _, n) =>
            {
                if (b is not Image image) return;
                if (n is VisualElement failed) failed.IsVisible = false;
                Subscribe(image);
            });

    public static VisualElement? GetFailedLabel(BindableObject image) => (VisualElement?)image.GetValue(FailedLabelProperty);
    public static void SetFailedLabel(BindableObject image, VisualElement? value) => image.SetValue(FailedLabelProperty, value);

    // Selhání se vyhodnocuje jen po přechodu načítání → hotovo (na začátku je IsLoading také false)
    private static readonly BindableProperty WasLoadingProperty =
        BindableProperty.CreateAttached("WasLoading", typeof(bool), typeof(CoverLoadingPulse), false);

    private static void Subscribe(Image image)
    {
        image.PropertyChanged -= OnImagePropertyChanged;
        image.PropertyChanged += OnImagePropertyChanged;
    }

    private static void OnPlaceholderChanged(BindableObject bindable, object? oldValue, object? newValue)
    {
        if (bindable is not Image image) return;

        if (oldValue is VisualElement oldPlaceholder) Stop(oldPlaceholder);
        if (newValue is not VisualElement) return;

        Subscribe(image);
        Update(image);
    }

    private static void OnImagePropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (sender is not Image image) return;
        if (e.PropertyName == nameof(Image.IsLoading))
        {
            Update(image);
        }
        else if (e.PropertyName == nameof(Image.Source))
        {
            // Recyklovaná karta v seznamu dostala jinou knihu – starý stav „není k dispozici“ neplatí
            image.SetValue(WasLoadingProperty, false);
            if (GetFailedLabel(image) is { } failed) failed.IsVisible = false;
        }
    }

    private static void Update(Image image)
    {
        var placeholder = GetPlaceholder(image);
        var failed = GetFailedLabel(image);

        if (image.IsLoading)
        {
            image.SetValue(WasLoadingProperty, true);
            if (failed != null) failed.IsVisible = false;
            if (placeholder != null) Start(placeholder, image);
            return;
        }

        if (placeholder != null) Stop(placeholder);
        if (failed != null && (bool)image.GetValue(WasLoadingProperty))
        {
            image.SetValue(WasLoadingProperty, false);
            failed.IsVisible = !HasImage(image);
        }
    }

    // Načítání skončilo – zobrazil se opravdu obrázek? (MAUI nemá událost „chyba načtení“)
    private static bool HasImage(Image image)
    {
#if ANDROID
        return image.Handler?.PlatformView is not Android.Widget.ImageView view || view.Drawable != null;
#else
        return true;
#endif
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
