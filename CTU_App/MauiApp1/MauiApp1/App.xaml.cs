using CtuApp.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Maui.Maps.Handlers;

namespace CtuApp;

public partial class App : Application
{
    private readonly DeviceRegistrationService _deviceRegistrationService;
    private readonly DataCache _dataCache;

    public App(DeviceRegistrationService deviceRegistrationService, DataCache dataCache, IServiceProvider serviceProvider)
    {
        _deviceRegistrationService = deviceRegistrationService;
        _dataCache = dataCache;

        InitializeComponent();
        ThemeService.InitializeTheme();
#if ANDROID
        // Systémové lišty sledují motiv i při změně systémového režimu (Auto)
        RequestedThemeChanged += (_, e) => CtuApp.Platforms.Android.StatusBarHelper.ApplyTheme(e.RequestedTheme);
#endif

#if ANDROID
        Microsoft.Maui.Maps.Handlers.MapPinHandler.Mapper.AppendToMapping("CustomPinImage", (handler, view) =>
        {
            var markerOptions = handler.PlatformView as Android.Gms.Maps.Model.MarkerOptions;
            var context = handler.MauiContext?.Context;
            if (markerOptions == null || context == null)
            {
                return;
            }

            if (view is ClusterPin clusterPin)
            {
                var bitmap = ClusterPinBitmapFactory.GetOrCreate(context, clusterPin.Count);
                if (bitmap != null)
                {
                    markerOptions.SetIcon(Android.Gms.Maps.Model.BitmapDescriptorFactory.FromBitmap(bitmap));
                    markerOptions.Anchor(0.5f, 0.5f);
                }
            }
            else if (view is CustomPinModel customPin)
            {
                string imageName = string.IsNullOrWhiteSpace(customPin.RocnikAkce) ? "pin_0" : $"pin_{customPin.RocnikAkce}";
                int resourceId = context.Resources.GetIdentifier(imageName, "drawable", context.PackageName);
                if (resourceId != 0)
                {
                    var originalBitmap = Android.Graphics.BitmapFactory.DecodeResource(context.Resources, resourceId);
                    if (originalBitmap != null)
                    {
                        // Piny jsou vektorové (pin_*.svg, 36×48 dp) - škálujeme na cílovou šířku v dp,
                        // ne zlomkem bitmapy (ta už odpovídá hustotě displeje)
                        float density = context.Resources?.DisplayMetrics?.Density ?? 3f;
                        int targetWidth = (int)(30 * density);
                        int targetHeight = (int)(originalBitmap.Height * (targetWidth / (float)originalBitmap.Width));

                        var scaledBitmap = Android.Graphics.Bitmap.CreateScaledBitmap(originalBitmap, targetWidth, targetHeight, true);

                        markerOptions.SetIcon(Android.Gms.Maps.Model.BitmapDescriptorFactory.FromBitmap(scaledBitmap));
                        markerOptions.Anchor(0.5f, 1.0f);
                    }
                }
            }
        });
#endif
#if IOS
        // Šablona pro budoucí iOS podporu - neaktivní, dokud CtuApp.csproj necílí net9.0-ios.
        // handler.PlatformView u MapPinHandler je na iOS typu MKAnnotationView.
        Microsoft.Maui.Maps.Handlers.MapPinHandler.Mapper.AppendToMapping("CustomPinImage", (handler, view) =>
        {
            if (handler.PlatformView is not MapKit.MKAnnotationView annotationView)
            {
                return;
            }

            if (view is ClusterPin clusterPin)
            {
                annotationView.Image = ClusterPinBitmapFactory.GetOrCreate(clusterPin.Count);
                annotationView.CenterOffset = new CoreGraphics.CGPoint(0, 0);
            }
            else if (view is CustomPinModel customPin)
            {
                string imageName = string.IsNullOrWhiteSpace(customPin.RocnikAkce) ? "pin_0" : $"pin_{customPin.RocnikAkce}";
                var image = UIKit.UIImage.FromBundle(imageName);
                if (image != null)
                {
                    annotationView.Image = image;
                    annotationView.CenterOffset = new CoreGraphics.CGPoint(0, -image.Size.Height / 2);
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

        // Registrace zařízení (JWT + FCM token) při startu: aplikace se po obnovení poslední záložky
        // nemusí otevřít na Deníku, kde se dosud spouštěla. Běží na pozadí, nic neblokuje.
        _ = _deviceRegistrationService.EnsureRegisteredAsync();
    }

    protected override void OnResume()
    {
        base.OnResume();

        // Po návratu z pozadí mohl uplynout den nebo se změnit stav na serveru:
        // Deník (pokud je vidět) si streak stáhne znovu, ostatní data obnoví TTL cache.
        if (Preferences.Get("AgreedToLegal", false))
            _dataCache.RequestStreakSync();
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