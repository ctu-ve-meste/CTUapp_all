using CtuApp.Services;

namespace CtuApp;

public partial class App : Application
{
    private readonly BookApiService _bookApiService;
    private readonly FirebaseService _firebaseService;

    // Obě služby se automaticky vstříknou z MauiProgram.cs
    public App(BookApiService bookApiService, FirebaseService firebaseService)
    {
        InitializeComponent();

        _bookApiService = bookApiService;
        _firebaseService = firebaseService;

        MainPage = new AppShell();
    }

    protected override async void OnStart()
    {
        base.OnStart();

        try
        {
            // 1. Nejprve vygenerujeme/ověříme JWT token a uložíme ho do Preferences
            await _bookApiService.EnsureAuthenticatedAsync();

            // 2. Poté spustíme Firebase službu, která si vytáhne JWT z Preferences,
            // stáhne FCM token z Googlu a pošle ho na backend
            await _firebaseService.RegisterDeviceAsync();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[App OnStart Chyba]: {ex.Message}");
        }
    }
}