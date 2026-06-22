using CtuApp.Services;
using Microsoft.Maui.Maps.Handlers;

namespace CtuApp;

public partial class App : Application
{
    private readonly BookApiService _bookApiService;
    private readonly FirebaseService _firebaseService;
    private bool _isRegisteredInSession = false; // Pojistka proti vícenásobnému volání

    public App(BookApiService bookApiService, FirebaseService firebaseService)
    {
        _bookApiService = bookApiService;
        _firebaseService = firebaseService;

        InitializeComponent();

        // Tvůj MapPinHandler kód zůstává stejný...
        MapPinHandler.Mapper.AppendToMapping("CustomPinImage", (handler, view) =>
        {
            if (view is CustomPinModel customPin)
            {
#if ANDROID
                var markerOptions = handler.PlatformView as Android.Gms.Maps.Model.MarkerOptions;
                if (markerOptions != null)
                {
                    string imageName = string.IsNullOrWhiteSpace(customPin.RocnikAkce) ? "pin_1" : $"pin_{customPin.RocnikAkce}";
                    var context = handler.MauiContext?.Context;
                    if (context != null)
                    {
                        int resourceId = context.Resources.GetIdentifier(imageName, "drawable", context.PackageName);
                        if (resourceId != 0)
                        {
                            markerOptions.SetIcon(Android.Gms.Maps.Model.BitmapDescriptorFactory.FromResource(resourceId));
                            markerOptions.Anchor(0.5f, 1.0f);
                        }
                    }
                }
#endif
            }
        });

        MainPage = new AppShell();
    }

    protected override async void OnStart()
    {
        base.OnStart();

        if (Connectivity.Current.NetworkAccess != NetworkAccess.Internet)
        {
            // Zobrazíme info a přihlásíme se k odběru změn sítě
            ShowNoInternetAlert();
            Connectivity.Current.ConnectivityChanged += OnConnectivityChanged;
            return;
        }

        await TryRegisterDeviceAsync();
    }

    private void ShowNoInternetAlert()
    {
        MainThread.BeginInvokeOnMainThread(async () =>
        {
            if (Application.Current?.MainPage != null)
            {
                await Application.Current.MainPage.DisplayAlert(
                    "Bez připojení",
                    "Aplikace momentálně nemá přístup k internetu. Jakmile se připojíte, potřebná data se stáhnou automaticky na pozadí.",
                    "OK");
            }
        });
    }

    private async void OnConnectivityChanged(object sender, ConnectivityChangedEventArgs e)
    {
        // Pokud internet naskočil a v této session ještě registrace neproběhla
        if (e.NetworkAccess == NetworkAccess.Internet && !_isRegisteredInSession)
        {
            // Hned se odhlásíme z eventu, ať to nevoláme zbytečně víckrát
            Connectivity.Current.ConnectivityChanged -= OnConnectivityChanged;

            await TryRegisterDeviceAsync();
        }
    }

    private async Task TryRegisterDeviceAsync()
    {
        try
        {
            await _bookApiService.EnsureAuthenticatedAsync();
            await _firebaseService.RegisterDeviceAsync();
            _isRegisteredInSession = true;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[App Registration Chyba]: {ex.Message}");

            // Pokud to spadlo (např. připojení naskočilo, ale backend je nedostupný), 
            // můžeme event znovu přihlásit pro další pokus.
            Connectivity.Current.ConnectivityChanged += OnConnectivityChanged;
        }
    }
}