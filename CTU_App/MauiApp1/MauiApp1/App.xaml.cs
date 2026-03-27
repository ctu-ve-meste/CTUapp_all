using Microsoft.Maui.Controls;
using Firebase;
using Firebase.Messaging;
namespace CtuApp;

public partial class App : Application
{
    private readonly FirebaseService _firebaseService;

    public App(FirebaseService firebaseService)
    {
        InitializeComponent();
        MainPage = new AppShell();
        _firebaseService = firebaseService; // Jen si službu ulož
    }

    protected override async void OnStart()
    {
        base.OnStart();
        // Spusť registraci až když aplikace reálně začíná žít na platformě
        await _firebaseService.RegisterDeviceAsync();
    }
}