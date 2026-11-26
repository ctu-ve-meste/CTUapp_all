using CtuApp.Services;
using CtuApp.Controls;
using CommunityToolkit.Maui.Core;
using CommunityToolkit.Maui.Alerts;
#if ANDROID
using CtuApp.Platforms.Android;
using CtuApp.Resources.Strings;
#endif

namespace CtuApp;

public partial class SettingsPage : ContentPage
{
    private readonly BookApiService _apiService;
    private DateTimeOffset? _tokenExpiryUtc;

    // Maps pill index → chip (Auto / Světlý / Tmavý)
    private ChipButton[] _pills = null!;

    public SettingsPage(BookApiService apiService)
    {
        InitializeComponent();
        _apiService = apiService;

        // Build lookup array after InitializeComponent so x:Name refs are live
        _pills = new[] { ThemePill0, ThemePill1, ThemePill2 };
    }

    // ── Lifecycle ────────────────────────────────────────────────────────

    protected override async void OnAppearing()
    {
        base.OnAppearing();

        // async void: jakákoli výjimka by ukončila aplikaci. SecureStorage na některých zařízeních
        // (Android Keystore, např. Xiaomi po obnovení zálohy) umí vyhodit výjimku.
        // Token se jen přečte kvůli Device ID a datu platnosti; nikde se nezobrazuje ani neposílá (bug list bod 16)
        string? token = null;
        try
        {
            token = await SecureStorage.Default.GetAsync("DeviceJwtToken");
        }
        catch (Exception ex)
        {
            CrashLog.Write("SettingsPage.SecureStorage", ex);
        }
        _tokenExpiryUtc = JwtHelper.GetExpiryUtc(token);
        DeviceIdRawLabel.Text = JwtHelper.GetDeviceIdFromJwt(token) ?? AppResources.Settings_UnknownId;
        VersionLabel.Text = string.Format(AppResources.Settings_VersionFormat, AppInfo.Current.VersionString);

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
        for (int i = 0; i < _pills.Length; i++)
            _pills[i].IsSelected = i == selectedIndex;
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
                Subject = AppResources.Settings_SupportSubject,
                Body = BuildSupportBody(),
                To = new List<string> { supportEmail }
            };
            await Email.Default.ComposeAsync(message);
        }
        catch (FeatureNotSupportedException)
        {
            await Clipboard.Default.SetTextAsync(supportEmail);
            await DisplayAlert(AppResources.Settings_EmailNotFoundTitle, string.Format(AppResources.Settings_EmailNotFoundFormat, supportEmail), AppResources.Common_Ok);
        }
        catch (Exception ex)
        {
            await DisplayAlert(AppResources.Common_Error, string.Format(AppResources.Settings_UnexpectedErrorFormat, ex.Message), AppResources.Common_Ok);
        }
    }

    // Diagnostika pro podporu bez přístupového tokenu: server dohledá vše podle Device ID
    private string BuildSupportBody()
    {
        string login = _tokenExpiryUtc is { } exp
            ? string.Format(exp > DateTimeOffset.UtcNow ? AppResources.Settings_LoginValidUntilFormat : AppResources.Settings_LoginExpiredFormat,
                exp.ToLocalTime().DateTime)
            : AppResources.Settings_LoginNone;

        var lastSync = Preferences.Get(MainPage.LastStreakSyncKey, DateTime.MinValue);
        string sync = lastSync == DateTime.MinValue
            ? AppResources.Settings_SyncNever
            : lastSync.ToLocalTime().ToString("d. M. yyyy H:mm", System.Globalization.CultureInfo.GetCultureInfo("cs-CZ"));

        return string.Format(AppResources.Settings_SupportBodyFormat,
            DeviceIdRawLabel.Text, AppInfo.Current.VersionString, AppInfo.Current.BuildString,
            DeviceInfo.VersionString, login, sync);
    }

    private async void OnCopyDeviceIdClicked(object sender, EventArgs e)
    {
        if (DeviceIdRawLabel.Text != AppResources.Settings_UnknownId && !string.IsNullOrWhiteSpace(DeviceIdRawLabel.Text))
        {
            await Clipboard.Default.SetTextAsync(DeviceIdRawLabel.Text);
            await Toast.Make(AppResources.Settings_Copied, ToastDuration.Short, 14).Show();
        }
        else
        {
            await Toast.Make(AppResources.Settings_IdNotLoaded, ToastDuration.Short, 14).Show();
        }
    }

    private async void OnShowTokenClicked(object sender, EventArgs e)
    {
        if (DeviceIdRawLabel.Text != AppResources.Settings_UnknownId && !string.IsNullOrWhiteSpace(DeviceIdRawLabel.Text))
        {
            await Clipboard.Default.SetTextAsync(DeviceIdRawLabel.Text);
            await DisplayAlert(AppResources.Settings_DeviceIdTitle,
                string.Format(AppResources.Settings_DeviceIdCopiedFormat, DeviceIdRawLabel.Text),
                AppResources.Common_Close);
        }
        else
        {
            await Toast.Make(AppResources.Settings_IdNotLoaded, ToastDuration.Short, 14).Show();
        }
    }

    private async void OnDeleteDataClicked(object sender, EventArgs e)
    {
        bool confirm = await DisplayAlert(AppResources.Settings_DeleteTitle,
            AppResources.Settings_DeleteText,
            AppResources.Settings_DeleteConfirm, AppResources.Common_Cancel);

        if (confirm)
        {
            bool success = await _apiService.DeleteDeviceDataAsync();

            if (success)
            {
                Preferences.Clear();
                await DisplayAlert(AppResources.Settings_DeletedTitle, AppResources.Settings_DeletedText, AppResources.Common_Ok);
                Application.Current!.Quit();
            }
            else
            {
                await DisplayAlert(AppResources.Common_Error, AppResources.Settings_DeleteFailed, AppResources.Common_Ok);
            }
        }
    }
}