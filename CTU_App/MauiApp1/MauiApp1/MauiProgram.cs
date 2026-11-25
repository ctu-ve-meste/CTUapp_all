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
// CTU_USE_PROD_API: opt-in for testing a Debug build against the production API
// (dotnet build -p:CtuUseProdApi=true); see CtuApp.csproj.
#if DEBUG && !CTU_USE_PROD_API
    private const string LocalDevIp = "192.168.0.57";
    public const string ApiBaseUrl = $"http://{LocalDevIp}:5000/api";
#else
    public const string ApiBaseUrl = "https://cvm.vzdyonline.cz/api";
#endif

    public static MauiApp CreateMauiApp()
    {
        // Neošetřené výjimky do logcatu (tag CtuApp) – diagnostika pádů bez Sentry
        CrashLog.Register();

        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
            .UseMauiCommunityToolkit()
            .UseMauiMaps()
            .UseLocalNotification()
            .UseSentry(options =>
            {
                // Zástupný nebo prázdný DSN (build bez Secrets.cs, CI bez secrets) = Sentry vypnuté,
                // jinak by neplatný DSN shodil start aplikace.
                bool dsnValid = IsValidSentryDsn(Secrets.SentryDsn);
                options.Dsn = dsnValid ? Secrets.SentryDsn : string.Empty;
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
                options.InitializeSdk = hasConsent && dsnValid;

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
                        // Brand: Merriweather Light pro text (alias "Merriweather" používá i C#)
                        fonts.AddFont("MerriweatherLight.ttf", "Merriweather");
                        fonts.AddFont("MerriweatherLightItalic.ttf", "MerriweatherItalic");
                        fonts.AddFont("MerriweatherBold.ttf", "MerriweatherBold");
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

        builder.Services.AddSingleton<DataCache>();
        builder.Services.AddSingleton<FirebaseService>();
        builder.Services.AddSingleton<BookApiService>();
        builder.Services.AddSingleton<DeviceRegistrationService>();
        builder.Services.AddSingleton<App>();
        builder.Services.AddTransient<ConsentPage>();
        builder.Services.AddTransient<BookDatingPage>();
        builder.Services.AddTransient<SettingsPage>();
        builder.Services.AddTransient<MapPage>();
        builder.Services.AddTransient<MainPage>();

        // Nastavení se otevírá z hlavičky jako push stránka (dřív 5. záložka)
        Routing.RegisterRoute("nastaveni", typeof(SettingsPage));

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

        // Bez šedého zvýraznění fokusu u vodorovných seznamů chipů (Android kreslí default focus highlight)
        Microsoft.Maui.Handlers.ScrollViewHandler.Mapper.AppendToMapping("NoFocusHighlight", (h, v) =>
        {
            if (OperatingSystem.IsAndroidVersionAtLeast(26))
                h.PlatformView.DefaultFocusHighlightEnabled = false;
        });

        // 2. Původní Picker handler (tento funguje dobře)
        Microsoft.Maui.Handlers.PickerHandler.Mapper.AppendToMapping("NoUnderline", (h, v) =>
        {
            h.PlatformView.Background = null;
        });
#endif
        return builder.Build();
    }
    // Platný Sentry DSN: https://<klíč>@<host>/<id projektu>
    private static bool IsValidSentryDsn(string? dsn) =>
        !string.IsNullOrWhiteSpace(dsn)
        && Uri.TryCreate(dsn, UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp)
        && !string.IsNullOrEmpty(uri.UserInfo)
        && uri.AbsolutePath.Trim('/').Length > 0;

    private static MauiAppBuilder RegisterFirebaseServices(this MauiAppBuilder builder)
    {
        builder.ConfigureLifecycleEvents(events =>
        {
            events.AddAndroid(android => android.OnCreate((activity, bundle) =>
            {
                // Spustit Firebase při startu aplikace POUZE pokud už uživatel souhlasil
                if (Preferences.Get("AgreedToLegal", false))
                {
                    FirebaseService.TryInitialize(activity);
                }
            }));
        });

        builder.Services.AddSingleton(CrossFirebaseCloudMessaging.Current);
        return builder;
    }
}