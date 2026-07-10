using CommunityToolkit.Maui;
using CtuApp.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Maui.LifecycleEvents;
using Plugin.Firebase.CloudMessaging;
using Plugin.LocalNotification;
namespace CtuApp;

public static class MauiProgram
{
#if DEBUG
    public const string ApiBaseUrl = "https://cvm.vzdyonline.cz/api";
#else
    public const string ApiBaseUrl = "https://cvm.vzdyonline.cz/api";
#endif

    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
            .UseMauiCommunityToolkit()
            .UseMauiMaps()
            .UseLocalNotification()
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

        builder.Services.AddHttpClient("CtuApi", client =>
        {
            client.Timeout = TimeSpan.FromSeconds(10);
        });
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