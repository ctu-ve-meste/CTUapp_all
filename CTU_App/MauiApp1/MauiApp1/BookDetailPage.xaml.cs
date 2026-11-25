using CtuApp.Models;
using CtuApp.Services;
using CtuApp.Controls;
using CommunityToolkit.Maui.Alerts;
using CommunityToolkit.Maui.Core;
using CtuApp.Resources.Strings;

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

    private async void OnChciCistClicked(object sender, EventArgs e) => await SafeToggleStatusAsync(0, ChciCistButton);
    private async void OnPraveCtuClicked(object sender, EventArgs e) => await SafeToggleStatusAsync(1, PraveCtuButton);
    private async void OnPrectenoClicked(object sender, EventArgs e) => await SafeToggleStatusAsync(2, PrectenoButton);

    // async void obsluhy: výjimka (síť, Toast) nesmí ukončit aplikaci
    private async Task SafeToggleStatusAsync(int targetStatus, ChipButton btn)
    {
        try
        {
            await ToggleStatusAsync(targetStatus, btn);
        }
        catch (Exception ex)
        {
            CrashLog.Write("BookDetailPage.ToggleStatus", ex);
        }
    }

    private async Task ToggleStatusAsync(int targetStatus, ChipButton btn)
    {
        // Pokud uživatel kliká na to samé tlačítko, chce status zrušit
        if (_book.StatusIndex == targetStatus)
        {
            var action = await DisplayActionSheet(AppResources.BookDetail_RemoveTitle, AppResources.Common_Cancel, AppResources.Common_Delete);

            if (action == AppResources.Common_Delete)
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

    private void SetActiveStatus(ChipButton active)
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
    private static void ApplyActiveStyle(ChipButton btn) => btn.IsSelected = true;
    private static void ApplyIdleStyle(ChipButton btn) => btn.IsSelected = false;

    // ── Backend ────────────────────────────────────────────────────────────

    private async Task ChangeStatusAsync(int statusIndex)
    {
        // 1. Pojistka: Přidáme do databáze (pokud tam už je, backend jen vrátí Ok)
        await _apiService.AddToTbrAsync(_book.Id);

        // 2. Nyní bezpečně změníme status (protože víme, že záznam existuje)
        bool success = await _apiService.UpdateStatusAsync(_book.Id, statusIndex);

        if (success)
            await Toast.Make(AppResources.BookDetail_StatusUpdated, ToastDuration.Short, 14).Show();
        else
            await DisplayAlert(AppResources.Common_Error, AppResources.BookDetail_SaveFailed, AppResources.Common_Ok);
    }
}
