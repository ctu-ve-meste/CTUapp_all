using Android.Net;
using CtuApp.Services;

namespace CtuApp;

public partial class SettingsPage : ContentPage
{
    private readonly BookApiService _apiService;
    public SettingsPage(BookApiService apiService)
    {
        InitializeComponent();
        _apiService = apiService;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();

        // Nastavení switche podle toho, v jakém módu aplikace aktuálně běží
        ThemeSwitch.IsToggled = Application.Current.RequestedTheme == AppTheme.Dark;

        // Vytáhne JWT, které se používá k identifikaci (nebo čisté DeviceId, pokud ho ukládáš zvlášť)
        string token = Preferences.Get("DeviceJwtToken", "Neznámé ID");
        DeviceIdLabel.Text = token;
    }

    private void OnThemeSwitchToggled(object sender, ToggledEventArgs e)
    {
        if (e.Value)
        {
            Application.Current.UserAppTheme = AppTheme.Dark;
        }
        else
        {
            Application.Current.UserAppTheme = AppTheme.Light;
        }
    }

    private async void OnPrivacyTapped(object sender, TappedEventArgs e)
    {
        // Odkaz na tvé hotové HTML
        await Launcher.OpenAsync("https://cvm.vzdyonline.cz/privacy.html");
    }

    private async void OnToSTapped(object sender, TappedEventArgs e)
    {
        // Až ho budeš mít, dej sem správný link. Zatím můžeš nechat směřovat na privacy nebo hlavní web.
        await Launcher.OpenAsync("https://cvm.vzdyonline.cz/tos.html");
    }

    private async void OnContactTapped(object sender, TappedEventArgs e)
    {
        string supportEmail = "ctuvemeste.cz@gmail.com";
        try
        {
            var message = new EmailMessage
            {
                Subject = "Podpora aplikace: Čtu ve městě",
                Body = $"\n\n\n--- Pro technickou podporu nemazat ---\nDevice JWT: {DeviceIdLabel.Text}\nVerze OS: {DeviceInfo.VersionString}",
                To = new List<string> { supportEmail }
            };
            await Email.Default.ComposeAsync(message);
        }
        catch (FeatureNotSupportedException)
        {
            // Fallback: Uložení do schránky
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
        if (DeviceIdLabel.Text != "Neznámé ID")
        {
            await Clipboard.Default.SetTextAsync(DeviceIdLabel.Text);
            await DisplayAlert("Zkopírováno", "Identifikátor zařízení byl zkopírován do schránky.", "OK");
        }
    }
    private async void OnShowTokenClicked(object sender, EventArgs e)
    {
        if (DeviceIdLabel.Text != "Neznámé ID" && DeviceIdLabel.Text != "...")
        {
            await DisplayAlert("Váš Device JWT Token", DeviceIdLabel.Text, "Zavřít");
        }
    }
    private async void OnDeleteDataClicked(object sender, EventArgs e)
    {
        bool confirm = await DisplayAlert("Smazat data?",
            "Opravdu chcete trvale smazat svou poličku a historii seznamky z našeho serveru? Tento krok nelze vzít zpět.",
            "Ano, smazat", "Zrušit");

        if (confirm)
        {
            // Tady zavoláš metodu z tvého API servisu (musíš si ho do SettingsPage injectnout přes konstruktor, stejně jako u ostatních stránek)
            bool success = await _apiService.DeleteDeviceDataAsync();

            if (success)
            {
                // Smažeš lokální token, aby appka zapomněla, že existovala
                Preferences.Remove("DeviceJwtToken");
                Preferences.Remove("SwipedBooksToday");

                await DisplayAlert("Smazáno", "Vaše data byla úspěšně smazána ze serveru. Aplikace se nyní restartuje/ukončí.", "OK");

                // Návrat na hlavní obrazovku nebo zavření aplikace (záleží na tvé logice)
                Application.Current.Quit();
            }
            else
            {
                await DisplayAlert("Chyba", "Nepodařilo se smazat data. Zkontrolujte připojení k internetu.", "OK");
            }
        }
    }
}