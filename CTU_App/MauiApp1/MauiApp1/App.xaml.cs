using CtuApp.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Maui.Maps.Handlers;

namespace CtuApp;

public partial class App : Application
{
    private readonly DeviceRegistrationService _deviceRegistrationService;

    public App(DeviceRegistrationService deviceRegistrationService, IServiceProvider serviceProvider)
    {
        _deviceRegistrationService = deviceRegistrationService;

        InitializeComponent();
        ThemeService.InitializeTheme();

#if ANDROID
        Microsoft.Maui.Maps.Handlers.MapPinHandler.Mapper.AppendToMapping("CustomPinImage", (handler, view) =>
        {
            if (view is CustomPinModel customPin)
            {
                var markerOptions = handler.PlatformView as Android.Gms.Maps.Model.MarkerOptions;
                if (markerOptions != null)
                {
                    string imageName = string.IsNullOrWhiteSpace(customPin.RocnikAkce) ? "pin_0" : $"pin_{customPin.RocnikAkce}";
                    var context = handler.MauiContext?.Context;
                    if (context != null)
                    {
                        int resourceId = context.Resources.GetIdentifier(imageName, "drawable", context.PackageName);
                        if (resourceId != 0)
                        {
                            var originalBitmap = Android.Graphics.BitmapFactory.DecodeResource(context.Resources, resourceId);
                            if (originalBitmap != null)
                            {
                                // Tady si případně uprav to dělení /3, kdyby to bylo pořád moc velké nebo naopak malé
                                int targetWidth = originalBitmap.Width / 3;
                                int targetHeight = originalBitmap.Height / 3;

                                var scaledBitmap = Android.Graphics.Bitmap.CreateScaledBitmap(originalBitmap, targetWidth, targetHeight, true);

                                markerOptions.SetIcon(Android.Gms.Maps.Model.BitmapDescriptorFactory.FromBitmap(scaledBitmap));
                                markerOptions.Anchor(0.5f, 1.0f);
                            }
                        }
                    }
                }
            }
        });
#endif
        bool hasAgreed = Preferences.Get("AgreedToLegal", false);
        MainPage = hasAgreed ? new AppShell() : serviceProvider.GetRequiredService<ConsentPage>();
    }

    protected override async void OnStart()
    {
        base.OnStart();

        if (!Preferences.Get("AgreedToLegal", false))
            return;

        if (Connectivity.Current.NetworkAccess != NetworkAccess.Internet)
        {
            ShowNoInternetAlert();
            Connectivity.Current.ConnectivityChanged += OnConnectivityChanged;
            return;
        }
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
        if (e.NetworkAccess == NetworkAccess.Internet && !_deviceRegistrationService.IsRegisteredInSession)
        {
            Connectivity.Current.ConnectivityChanged -= OnConnectivityChanged;
            await _deviceRegistrationService.EnsureRegisteredAsync();
        }
    }
}