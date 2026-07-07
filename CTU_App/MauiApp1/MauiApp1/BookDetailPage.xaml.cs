using CtuApp.Models;
using CtuApp.Services;
using CommunityToolkit.Maui.Alerts;
using CommunityToolkit.Maui.Core;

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

    private async void OnChciCistClicked(object sender, EventArgs e) => await ToggleStatusAsync(0, ChciCistButton);
    private async void OnPraveCtuClicked(object sender, EventArgs e) => await ToggleStatusAsync(1, PraveCtuButton);
    private async void OnPrectenoClicked(object sender, EventArgs e) => await ToggleStatusAsync(2, PrectenoButton);

    private async Task ToggleStatusAsync(int targetStatus, Button btn)
    {
        // Pokud uživatel kliká na to samé tlačítko, chce status zrušit
        if (_book.StatusIndex == targetStatus)
        {
            var action = await DisplayActionSheet("Odstranit knihu z poličky?", "Zrušit", "Smazat");

            if (action == "Smazat")
            {
                ApplyIdleStyle(btn);
                _book.StatusIndex = -1;
                await _apiService.RemoveFromTbrAsync(_book.Id);
            }
            return;
        }
        // Jinak nastavujeme nový status
        SetActiveStatus(btn);
        _book.StatusIndex = targetStatus;
        await ChangeStatusAsync(targetStatus);
    }

    // ── Button state helpers ───────────────────────────────────────────────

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
    private void ApplyActiveStyle(Button btn)
    {
        btn.BackgroundColor = ResolveColor("AccentYear3");
        btn.TextColor = ResolveColor("BrandBlack");
    }
    private void ApplyIdleStyle(Button btn)
    {
        btn.BackgroundColor = ResolveColor("PageBgLight", "PageBgDark");
        btn.TextColor = ResolveColor("TextPrimaryLight", "TextPrimaryDark");
    }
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
            await Toast.Make($"Status knihy byl aktualizován.", ToastDuration.Short, 14).Show();
        else
            await DisplayAlert("Chyba", "Něco se pokazilo při ukládání.", "OK");
    }
}
