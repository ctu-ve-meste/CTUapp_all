using CtuApp.Services;
using CommunityToolkit.Maui.Core;
using CommunityToolkit.Maui.Alerts;
#if ANDROID
using CtuApp.Platforms.Android;
#endif

namespace CtuApp;

public partial class SettingsPage : ContentPage
{
    private readonly BookApiService _apiService;

    // Maps pill index → the two Border + Label XAML elements for that pill
    private (Border border, Label label)[] _pills = null!;

    public SettingsPage(BookApiService apiService)
    {
        InitializeComponent();
        _apiService = apiService;

        // Build lookup array after InitializeComponent so x:Name refs are live
        _pills = new[]
        {
            (ThemePill0, ThemePillLabel0),
            (ThemePill1, ThemePillLabel1),
            (ThemePill2, ThemePillLabel2),
        };
    }

    // ── Lifecycle ────────────────────────────────────────────────────────

    protected override void OnAppearing()
    {
        base.OnAppearing();

        string token = Preferences.Get("DeviceJwtToken", "Neznámé ID");
        DeviceIdLabel.Text = token;
        DeviceIdRawLabel.Text = JwtHelper.GetDeviceIdFromJwt(token) ?? "Neznámé";

        // Reflect whatever theme is currently active (restored by ThemeService.InitializeTheme)
        UpdatePillVisuals(ThemeService.CurrentPillIndex);

        // Keep pills in sync if the OS theme changes while the page is open
        Application.Current!.RequestedThemeChanged += OnOsThemeChanged;
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        Application.Current!.RequestedThemeChanged -= OnOsThemeChanged;
    }

    // ── OS theme change (user flipped system dark mode) ──────────────────

    private void OnOsThemeChanged(object sender, AppThemeChangedEventArgs e)
    {
        if (ThemeService.CurrentPillIndex == 0)
        {
#if ANDROID
            StatusBarHelper.ApplyTheme(e.RequestedTheme);
#endif
            ForceVisualRefresh(Application.Current!.Windows[0].Page);
        }
        // Pill visuals don't change — the selection is still "Auto".
    }

    // ── Pill tap ─────────────────────────────────────────────────────────

    private void OnThemePillTapped(object sender, TappedEventArgs e)
    {
        if (e.Parameter is not string indexStr || !int.TryParse(indexStr, out int index))
            return;

        // 1. Persist + apply UserAppTheme via ThemeService
        ThemeService.Apply(index);

        // 2. Immediately repaint Android status bar / nav bar
#if ANDROID
        var resolvedTheme = index switch
        {
            1 => AppTheme.Light,
            2 => AppTheme.Dark,
            _ => Application.Current!.RequestedTheme   // OS value when Auto
        };
        StatusBarHelper.ApplyTheme(resolvedTheme);
#endif

        // 3. Force AppThemeBinding image sources to repaint
        foreach (var window in Application.Current!.Windows)
            ForceVisualRefresh(window.Page);

        // 4. Update pill visuals
        UpdatePillVisuals(index);
    }

    // ── Pill visual state ────────────────────────────────────────────────
    private void UpdatePillVisuals(int selectedIndex)
    {
        bool isDark = Application.Current!.RequestedTheme == AppTheme.Dark;

        Color activeBg = (Color)Application.Current.Resources["AccentYear3"];
        Color activeStroke = activeBg;
        Color activeText = (Color)Application.Current.Resources["BrandBlack"];

        Color inactiveBg = isDark
            ? (Color)Application.Current.Resources["SurfaceDark"]
            : (Color)Application.Current.Resources["SurfaceLight"];
        Color inactiveStroke = isDark
            ? (Color)Application.Current.Resources["SeparatorDark"]
            : (Color)Application.Current.Resources["SeparatorLight"];
        Color inactiveText = isDark
            ? (Color)Application.Current.Resources["TextMutedDark"]
            : (Color)Application.Current.Resources["TextMutedLight"];

        for (int i = 0; i < _pills.Length; i++)
        {
            bool active = i == selectedIndex;
            _pills[i].border.BackgroundColor = active ? activeBg : inactiveBg;
            _pills[i].border.Stroke = active ? activeStroke : inactiveStroke;
            _pills[i].label.TextColor = active ? activeText : inactiveText;
        }
    }

    // ── Visual tree refresh (unchanged from original) ────────────────────

    private static void ForceVisualRefresh(Element element)
    {
        if (element is Image img)
        {
            var src = img.Source;
            img.Source = null;
            img.Source = src;
        }

        if (element is IVisualTreeElement tree)
        {
            foreach (var child in tree.GetVisualChildren())
            {
                if (child is Element childElement)
                    ForceVisualRefresh(childElement);
            }
        }
    }

    // ── Existing handlers (unchanged) ────────────────────────────────────

    private async void OnPrivacyTapped(object sender, TappedEventArgs e)
    {
        await Launcher.OpenAsync("https://www.ctuvemeste.cz/app/privacy-policy");
    }

    private async void OnToSTapped(object sender, TappedEventArgs e)
    {
        await Launcher.OpenAsync("https://www.ctuvemeste.cz/app/tos");
    }

    private async void OnContactTapped(object sender, TappedEventArgs e)
    {
        string supportEmail = "ctuvemeste.cz@gmail.com";
        try
        {
            var message = new EmailMessage
            {
                Subject = "Podpora aplikace: Čtu ve městě",
                Body = $"\n\n\n--- Pro technickou podporu nemazat ---\nDevice ID: {DeviceIdRawLabel.Text}\nDevice JWT: {DeviceIdLabel.Text}\nVerze OS: {DeviceInfo.VersionString}",
                To = new List<string> { supportEmail }
            };
            await Email.Default.ComposeAsync(message);
        }
        catch (FeatureNotSupportedException)
        {
            await Clipboard.Default.SetTextAsync(supportEmail);
            await DisplayAlert("E-mail nebyl nalezen", $"Nepodařilo se otevřít e-mail. Adresa {supportEmail} byla zkopírována do schránky.", "OK");
        }
        catch (Exception ex)
        {
            await DisplayAlert("Chyba", $"Došlo k neočekávané chybě: {ex.Message}", "OK");
        }
    }

    private async void OnCopyDeviceIdClicked(object sender, EventArgs e)
    {
        if (DeviceIdRawLabel.Text != "Neznámé" && !string.IsNullOrWhiteSpace(DeviceIdRawLabel.Text))
        {
            await Clipboard.Default.SetTextAsync(DeviceIdRawLabel.Text);
            await Toast.Make("Zkopírováno do schránky", ToastDuration.Short, 14).Show();
        }
        else
        {
            await Toast.Make("ID zatím není načteno, zkus to za chvíli.", ToastDuration.Short, 14).Show();
        }
    }

    private async void OnShowTokenClicked(object sender, EventArgs e)
    {
        if (DeviceIdRawLabel.Text != "Neznámé" && !string.IsNullOrWhiteSpace(DeviceIdRawLabel.Text))
        {
            await Clipboard.Default.SetTextAsync(DeviceIdRawLabel.Text);
            await DisplayAlert("ID zařízení",
                DeviceIdRawLabel.Text + "\n\n(Zkopírováno do schránky)",
                "Zavřít");
        }
        else
        {
            await Toast.Make("ID zatím není načteno, zkus to za chvíli.", ToastDuration.Short, 14).Show();
        }
    }

    private async void OnDeleteDataClicked(object sender, EventArgs e)
    {
        bool confirm = await DisplayAlert("Smazat data?",
            "Opravdu chcete trvale smazat svou poličku a historii seznamky z našeho serveru? Tento krok nelze vzít zpět.",
            "Ano, smazat", "Zrušit");

        if (confirm)
        {
            bool success = await _apiService.DeleteDeviceDataAsync();

            if (success)
            {
                Preferences.Remove("DeviceJwtToken");
                Preferences.Remove("SwipedBooksToday");

                await DisplayAlert("Smazáno", "Vaše data byla úspěšně smazána ze serveru. Aplikace se nyní restartuje/ukončí.", "OK");
                Application.Current!.Quit();
            }
            else
            {
                await DisplayAlert("Chyba", "Nepodařilo se smazat data. Zkontrolujte připojení k internetu.", "OK");
            }
        }
    }
}