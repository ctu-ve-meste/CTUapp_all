using CtuApp.Resources.Strings;
using CtuApp.Services;

namespace CtuApp.Controls;

/// <summary>
/// Značkový indikátor načítání místo systémového kolečka: hřbety knih „/ | | / | /“, které postupně
/// „vlní“ (malý posun nahoru + průhlednost). Stejné API jako ActivityIndicator (IsRunning), takže jde
/// zaměnit bez změny kódu stránky. Animace běží jen když je ovladač vidět a připojený; při vypnutých
/// animacích v systému zůstane statický. Volitelný SlowText se ukáže, když načítání trvá déle než 5 s.
/// </summary>
public class SpinesLoader : ContentView
{
    private const string AnimationName = "SpinesWave";
    private const uint CycleMs = 1200;
    private const double PhaseStep = 0.12;     // posun vlny mezi sousedními hřbety
    private const double WaveWidth = 0.4;      // jakou část cyklu je hřbet „ve vlně“
    private static readonly TimeSpan SlowAfter = TimeSpan.FromSeconds(5);
    private static readonly string[] Glyphs = ["/", "|", "|", "/", "|", "/"];

    public static readonly BindableProperty IsRunningProperty =
        BindableProperty.Create(nameof(IsRunning), typeof(bool), typeof(SpinesLoader), false,
            propertyChanged: (b, _, _) => ((SpinesLoader)b).UpdateAnimation());

    public static readonly BindableProperty GlyphSizeProperty =
        BindableProperty.Create(nameof(GlyphSize), typeof(double), typeof(SpinesLoader), 18d,
            propertyChanged: (b, _, _) => ((SpinesLoader)b).ApplySize());

    public static readonly BindableProperty SlowTextProperty =
        BindableProperty.Create(nameof(SlowText), typeof(string), typeof(SpinesLoader), string.Empty);

    /// <summary>Běží animace (stejně jako ActivityIndicator.IsRunning).</summary>
    public bool IsRunning { get => (bool)GetValue(IsRunningProperty); set => SetValue(IsRunningProperty, value); }

    /// <summary>Velikost písma hřbetů v dp (výchozí 18).</summary>
    public double GlyphSize { get => (double)GetValue(GlyphSizeProperty); set => SetValue(GlyphSizeProperty, value); }

    /// <summary>Text pod indikátorem, když načítání trvá déle než 5 s (prázdný = nezobrazovat).</summary>
    public string SlowText { get => (string)GetValue(SlowTextProperty); set => SetValue(SlowTextProperty, value); }

    private readonly List<Label> _glyphs = [];
    private readonly Label _slowLabel;
    private bool _attached;
    private bool _animating;
    private IDispatcherTimer? _slowTimer;

    public SpinesLoader()
    {
        var row = new HorizontalStackLayout { Spacing = 1, HorizontalOptions = LayoutOptions.Center };
        foreach (var g in Glyphs)
        {
            var label = new Label
            {
                Text = g,
                FontFamily = "BricolageBold",
                HorizontalTextAlignment = TextAlignment.Center,
                VerticalOptions = LayoutOptions.Center,
                InputTransparent = true,
            };
            Theme.Set(label, Label.TextColorProperty, "Ink");
            AutomationProperties.SetIsInAccessibleTree(label, false);
            _glyphs.Add(label);
            row.Add(label);
        }

        _slowLabel = new Label
        {
            Style = (Style)Application.Current!.Resources["Meta"],
            HorizontalTextAlignment = TextAlignment.Center,
            HorizontalOptions = LayoutOptions.Center,
            IsVisible = false,
        };

        Content = new VerticalStackLayout { Spacing = 6, Children = { row, _slowLabel } };
        InputTransparent = true;
        SemanticProperties.SetDescription(this, AppResources.Common_Loading);
        ApplySize();

        Loaded += (_, _) => { _attached = true; UpdateAnimation(); };
        Unloaded += (_, _) => { _attached = false; UpdateAnimation(); };
        PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(IsVisible)) UpdateAnimation();
        };
    }

    private void ApplySize()
    {
        foreach (var g in _glyphs)
        {
            g.FontSize = GlyphSize;
            // místo pro posun nahoru, aby se rozvržení během animace neměnilo
            g.Padding = new Thickness(0, GlyphSize * 0.3, 0, 0);
        }
    }

    private void UpdateAnimation()
    {
        bool shouldRun = IsRunning && IsVisible && _attached;
        if (shouldRun == _animating) return;
        _animating = shouldRun;

        if (shouldRun)
        {
            StartSlowTimer();
            if (AnimationsDisabled())
            {
                SetStatic();
                return;
            }
            var animation = new Animation(Step, 0, 1);
            animation.Commit(this, AnimationName, length: CycleMs, easing: Easing.Linear, repeat: () => _animating);
        }
        else
        {
            this.AbortAnimation(AnimationName);
            StopSlowTimer();
            SetStatic();
        }
    }

    // t = 0..1 v rámci cyklu; každý hřbet je ve „vlně“ s posunutou fází
    private void Step(double t)
    {
        double lift = GlyphSize * 0.25;
        for (int i = 0; i < _glyphs.Count; i++)
        {
            double phase = t - i * PhaseStep;
            phase -= Math.Floor(phase);
            double amp = phase < WaveWidth ? Math.Sin(phase / WaveWidth * Math.PI) : 0;
            _glyphs[i].TranslationY = -amp * lift;
            _glyphs[i].Opacity = 0.35 + 0.65 * amp;
        }
    }

    private void SetStatic()
    {
        foreach (var g in _glyphs)
        {
            g.TranslationY = 0;
            g.Opacity = 1;
        }
    }

    private void StartSlowTimer()
    {
        _slowLabel.IsVisible = false;
        if (string.IsNullOrEmpty(SlowText) || Dispatcher is null) return;
        _slowTimer ??= Dispatcher.CreateTimer();
        _slowTimer.Interval = SlowAfter;
        _slowTimer.IsRepeating = false;
        _slowTimer.Tick -= OnSlow;
        _slowTimer.Tick += OnSlow;
        _slowTimer.Start();
    }

    private void StopSlowTimer()
    {
        _slowTimer?.Stop();
        _slowLabel.IsVisible = false;
    }

    private void OnSlow(object? sender, EventArgs e)
    {
        if (!_animating) return;
        _slowLabel.Text = SlowText;
        _slowLabel.IsVisible = true;
    }

    // Uživatel si v systému vypnul animace (Možnosti pro vývojáře / usnadnění) → bez pohybu
    private static bool AnimationsDisabled()
    {
#if ANDROID
        try
        {
            var resolver = Android.App.Application.Context.ContentResolver;
            return Android.Provider.Settings.Global.GetFloat(resolver, Android.Provider.Settings.Global.AnimatorDurationScale, 1f) == 0f;
        }
        catch
        {
            return false;
        }
#else
        return false;
#endif
    }
}
