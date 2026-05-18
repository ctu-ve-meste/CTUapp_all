using CtuApp.Services;

namespace CtuApp;

public partial class App : Application
{
    public App()
    {
        InitializeComponent();
        MainPage = new AppShell();
    }

    protected override async void OnStart()
    {
        base.OnStart();
        
        // Inicializace služby a ověření/vygenerování JWT tokenu při startu
        var apiService = new BookApiService();
        await apiService.EnsureAuthenticatedAsync();
    }
}