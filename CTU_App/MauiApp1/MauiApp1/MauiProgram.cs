using CommunityToolkit.Maui;
using CtuApp.Services;
using System.Linq;
using Microsoft.Extensions.Logging;
using Microsoft.Maui.LifecycleEvents;
using Plugin.Firebase.CloudMessaging;
using Plugin.LocalNotification;
namespace CtuApp;

public static class MauiProgram
{
#if DEBUG
    // TODO: Vlož sem lokální IPv4 adresu svého PC na Wi-Fi (viz `hostname -I` na Linuxu).
    // Port 5000 odpovídá mapování v docker-compose.yml ("0.0.0.0:5000:8080").
    private const string LocalDevIp = "192.168.0.57";
    public const string ApiBaseUrl = $"http://{LocalDevIp}:5000/api";
#else
    public const string ApiBaseUrl = "https://10.182.134.131:5000/api";
#endif

    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
            .UseMauiCommunityToolkit()
            .UseMauiMaps()
            .UseLocalNotification()
            .UseSentry(options =>
            {
                options.Dsn = "https://7ecd6943c9ec908001ac22ff76be4e7d@o4511953800331264.ingest.de.sentry.io/4511953833164880";
                options.CaptureFailedRequests = true;
                options.TracesSampleRate = 1.0;
#if DEBUG
                options.Debug = true;
                options.Release = "cz.ctuvemeste.app.dev@1.10.0";
#else
                options.Debug = false;
                options.Release = "cz.ctuvemeste.app@1.10.0";
#endif

                // Sentry se spustí pouze tehdy, pokud uživatel dříve souhlasil
                bool hasConsent = Preferences.Get("AgreedToLegal", false);
                options.InitializeSdk = hasConsent;

                options.SetBeforeSend((sentryEvent, hint) =>
                {
                    if (sentryEvent.Request?.Headers is IDictionary<string, string> headers)
                    {
                        headers.Remove("Authorization");
                        headers.Remove("Cookie");
                    }
                    return sentryEvent;
                });

                options.SetBeforeBreadcrumb(crumb =>
                {
                    if (crumb.Data is IDictionary<string, string> data)
                    {
                        data.Remove("Authorization");
                    }
                    return crumb;
                });
            })
            .RegisterFirebaseServices()
                    .ConfigureFonts(fonts =>
                    {
                        fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");           // První je název souboru, druhé je přezdívka pro XAML
                        fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
                        fonts.AddFont("merriweather.ttf", "Merriweather");
                        fonts.AddFont("merriweatheritalic.ttf", "MerriweatherItalic");
                        fonts.AddFont("bricolage.ttf", "Bricolage");
                        fonts.AddFont("bricolagebold.ttf", "BricolageBold");
                    });
        builder.ConfigureEssentials();

        builder.Services.AddTransient<SentryHttpMessageHandler>();
        builder.Services.AddHttpClient("CtuApi", client =>
        {
            client.Timeout = TimeSpan.FromSeconds(10);
        })
            .AddHttpMessageHandler<SentryHttpMessageHandler>();
        builder.Services.AddTransient(sp =>
            sp.GetRequiredService<IHttpClientFactory>().CreateClient("CtuApi"));

        builder.Services.AddSingleton<FirebaseService>();
        builder.Services.AddSingleton<BookApiService>();
        builder.Services.AddSingleton<DeviceRegistrationService>();
        builder.Services.AddSingleton<App>();
        builder.Services.AddTransient<ConsentPage>();
        builder.Services.AddTransient<BookDatingPage>();
        builder.Services.AddTransient<SettingsPage>();
        builder.Services.AddTransient<MapPage>();
        builder.Services.AddTransient<MainPage>();

#if DEBUG
        builder.Logging.AddDebug();
#endif
#if ANDROID
        // 1. Očistíme ENTRY (naše nové vyhledávání) od podtrhávací čáry
        Microsoft.Maui.Handlers.EntryHandler.Mapper.AppendToMapping("NoUnderline", (h, v) =>
        {
            h.PlatformView.BackgroundTintList = Android.Content.Res.ColorStateList.ValueOf(Android.Graphics.Color.Transparent);
            h.PlatformView.Background = null;
        });

        // 2. Původní Picker handler (tento funguje dobře)
        Microsoft.Maui.Handlers.PickerHandler.Mapper.AppendToMapping("NoUnderline", (h, v) =>
        {
            h.PlatformView.Background = null;
        });
#endif
        return builder.Build();
    }
    private static MauiAppBuilder RegisterFirebaseServices(this MauiAppBuilder builder)
    {
        builder.ConfigureLifecycleEvents(events =>
        {
            events.AddAndroid(android => android.OnCreate((activity, bundle) =>
            {
                // Spustit Firebase při startu aplikace POUZE pokud už uživatel souhlasil
                if (Preferences.Get("AgreedToLegal", false))
                {
                    Firebase.FirebaseApp.InitializeApp(activity);
                }
            }));
        });

        builder.Services.AddSingleton(CrossFirebaseCloudMessaging.Current);
        return builder;
    }
}