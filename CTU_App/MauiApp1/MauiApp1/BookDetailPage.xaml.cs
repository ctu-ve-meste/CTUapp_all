using CtuApp.Models;
using CtuApp.Services;

namespace CtuApp;

public partial class BookDetailPage : ContentPage
{
    private readonly Book _book;
    private readonly BookApiService _apiService;

    public BookDetailPage(Book book, BookApiService apiService)
    {
        InitializeComponent();
        _book = book;
        _apiService = apiService;
        BindingContext = _book;

        var activeButton = _book.StatusIndex switch
        {
            0 => ChciCistButton,
            1 => PraveCtuButton,
            2 => PrectenoButton,
            _ => null
        };

        if (activeButton is not null)
            SetActiveStatus(activeButton);
        else
        {
            ApplyIdleStyle(ChciCistButton);
            ApplyIdleStyle(PraveCtuButton);
            ApplyIdleStyle(PrectenoButton);
        }
    }

    // ── Back navigation ────────────────────────────────────────────────────
    private async void OnBackClicked(object sender, EventArgs e)
        => await Navigation.PopAsync();

    // ── Status button handlers ─────────────────────────────────────────────

    private async void OnChciCistClicked(object sender, EventArgs e)
    {
        SetActiveStatus(ChciCistButton);
        await ChangeStatusAsync(0);
    }

    private async void OnPraveCtuClicked(object sender, EventArgs e)
    {
        SetActiveStatus(PraveCtuButton);
        await ChangeStatusAsync(1);
    }

    private async void OnPrectenoClicked(object sender, EventArgs e)
    {
        SetActiveStatus(PrectenoButton);
        await ChangeStatusAsync(2);
    }

    // ── Button state helpers ───────────────────────────────────────────────

    /// <summary>
    /// Marks <paramref name="active"/> as the selected status pill and resets
    /// the other two to their idle appearance — all colours pulled from the
    /// global resource dictionary so they honour Light / Dark mode.
    /// </summary>
    private void SetActiveStatus(Button active)
    {
        var all = new[] { ChciCistButton, PraveCtuButton, PrectenoButton };
        foreach (var btn in all)
        {
            if (btn == active)
                ApplyActiveStyle(btn);
            else
                ApplyIdleStyle(btn);
        }
    }

    /// <summary>
    /// Active pill: accent lavender background, brand-black text — mirrors the
    /// "Čtu" button's inverted palette logic from ReadBtnBg/ReadBtnText tokens.
    /// </summary>
    private void ApplyActiveStyle(Button btn)
    {
        btn.BackgroundColor = ResolveColor("AccentYear3");
        btn.TextColor = ResolveColor("BrandBlack");
    }

    /// <summary>
    /// Idle pill: blends into the Surface container it sits inside.
    /// Uses the page background so it visually "disappears" until tapped.
    /// </summary>
    private void ApplyIdleStyle(Button btn)
    {
        btn.BackgroundColor = ResolveColor("PageBgLight", "PageBgDark");
        btn.TextColor = ResolveColor("TextPrimaryLight", "TextPrimaryDark");
    }

    /// <summary>
    /// Reads a colour token from the merged application resource dictionary.
    /// Accepts an optional dark-mode key; falls back to the light key when the
    /// dark key is absent or when running in Light theme.
    /// </summary>
    private Color ResolveColor(string lightKey, string? darkKey = null)
    {
        var resources = Application.Current?.Resources;
        if (resources is null) return Colors.Transparent;

        bool isDark = Application.Current!.RequestedTheme == AppTheme.Dark;
        string key = (isDark && darkKey is not null) ? darkKey : lightKey;

        return resources.TryGetValue(key, out var raw) && raw is Color c
            ? c
            : Colors.Transparent;
    }

    // ── Backend ────────────────────────────────────────────────────────────

    private async Task ChangeStatusAsync(int statusIndex)
    {
        // 1. Pojistka: Přidáme do databáze (pokud tam už je, backend jen vrátí Ok)
        await _apiService.AddToTbrAsync(_book.Id);

        // 2. Nyní bezpečně změníme status (protože víme, že záznam existuje)
        bool success = await _apiService.UpdateStatusAsync(_book.Id, statusIndex);

        if (success)
            await DisplayAlert("Uloženo", "Status knihy byl úspěšně aktualizován.", "OK");
        else
            await DisplayAlert("Chyba", "Něco se pokazilo při ukládání.", "OK");
    }
}
