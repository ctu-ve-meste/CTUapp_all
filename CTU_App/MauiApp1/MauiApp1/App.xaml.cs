using CtuApp.Services;
using Microsoft.Maui.Maps.Handlers;

namespace CtuApp;

public partial class App : Application
{
    private readonly BookApiService _bookApiService;
    private readonly FirebaseService _firebaseService;

    // 1. ZMĚNA: Přidání parametrů do konstruktoru
    public App(BookApiService bookApiService, FirebaseService firebaseService)
    {
        // 2. ZMĚNA: Uložení získaných služeb do privátních proměnných
        _bookApiService = bookApiService;
        _firebaseService = firebaseService;

        InitializeComponent();

        MapPinHandler.Mapper.AppendToMapping("CustomPinImage", (handler, view) =>
        {
            if (view is CustomPinModel customPin)
            {
#if ANDROID
                var markerOptions = handler.PlatformView as Android.Gms.Maps.Model.MarkerOptions;

                if (markerOptions != null)
                {
                    // Určení názvu obrázku podle ročníku
                    string imageName = string.IsNullOrWhiteSpace(customPin.RocnikAkce) ? "pin_1" : $"pin_{customPin.RocnikAkce}";

                    // Získání kontextu pro přístup k Android souborům
                    var context = handler.MauiContext?.Context;
                    if (context != null)
                    {
                        // Najde interní ID vygenerovaného obrázku
                        int resourceId = context.Resources.GetIdentifier(imageName, "drawable", context.PackageName);

                        if (resourceId != 0) // Pokud obrázek existuje
                        {
                            // Aplikuje tvé PNG na špendlík
                            markerOptions.SetIcon(Android.Gms.Maps.Model.BitmapDescriptorFactory.FromResource(resourceId));

                            // Ukotvení: X = 0.5 (střed), Y = 1.0 (spodek). Zaručí, že špička ukazuje přesně na souřadnice.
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

        try
        {
            // Nyní už proměnné nejsou null a volání projde
            await _bookApiService.EnsureAuthenticatedAsync();
            await _firebaseService.RegisterDeviceAsync();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[App OnStart Chyba]: {ex.Message}");
        }
    }
}