namespace CtuApp;

public partial class ConsentPage : ContentPage
{
    private readonly Services.DeviceRegistrationService _deviceRegistrationService;

    public ConsentPage(Services.DeviceRegistrationService deviceRegistrationService)
    {
        InitializeComponent();
        _deviceRegistrationService = deviceRegistrationService;
    }

    private async void OnPrivacyTapped(object sender, TappedEventArgs e)
        => await Launcher.OpenAsync("https://www.ctuvemeste.cz/app/privacy-policy");

    private async void OnToSTapped(object sender, TappedEventArgs e)
        => await Launcher.OpenAsync("https://www.ctuvemeste.cz/app/tos");

    private void OnAgreeClicked(object sender, EventArgs e)
    {
        Preferences.Set("AgreedToLegal", true);

        // Manuální inicializace Firebase těsně po udělení souhlasu (pro platformu Android)
#if ANDROID
        var activity = Microsoft.Maui.ApplicationModel.Platform.CurrentActivity;
        if (activity != null)
        {
            Firebase.FirebaseApp.InitializeApp(activity);
        }
#endif

        Application.Current.MainPage = new AppShell();
        _ = _deviceRegistrationService.EnsureRegisteredAsync();
    }
}