namespace CtuApp;

public partial class ConsentPage : ContentPage
{
    public ConsentPage()
    {
        InitializeComponent();
    }

    private async void OnPrivacyTapped(object sender, TappedEventArgs e)
        => await Launcher.OpenAsync("https://www.ctuvemeste.cz/app/privacy-policy");

    private async void OnToSTapped(object sender, TappedEventArgs e)
        => await Launcher.OpenAsync("https://www.ctuvemeste.cz/app/tos");

    private void OnAgreeClicked(object sender, EventArgs e)
    {
        // Persist consent — checked on every subsequent launch
        Preferences.Set("AgreedToLegal", true);

        // Replace this page with the full app shell
        // Using Application.Current.MainPage avoids pushing ConsentPage
        // onto a navigation stack the user could pop back to
        Application.Current.MainPage = new AppShell();
    }
}
