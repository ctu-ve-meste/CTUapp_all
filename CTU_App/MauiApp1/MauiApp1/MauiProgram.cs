using CommunityToolkit.Maui;
using CtuApp.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Maui.LifecycleEvents;
using Plugin.Firebase.CloudMessaging;
using Plugin.LocalNotification;
namespace CtuApp;

public static class MauiProgram
{
    // Centralized backend base URL — single source of truth used by BookApiService,
    // FirebaseService and MapPage instead of three separate hardcoded #if DEBUG blocks.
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

        // --- HttpClientFactory ---------------------------------------------------
        // One named, pooled client shared by every consumer that talks to the CtuApp API.
        // The factory owns the SocketsHttpHandler pool behind this — see explanation below.
        builder.Services.AddHttpClient("CtuApi", client =>
        {
            client.Timeout = TimeSpan.FromSeconds(10);
        });

        // Bridge registration: lets any class — including Singletons like BookApiService
        // and FirebaseService, and Pages like MapPage — take a plain "HttpClient httpClient"
        // constructor parameter and still receive a factory-managed, pooled client instead
        // of "new HttpClient()". Resolved once per consumer's own lifetime.
        builder.Services.AddTransient(sp =>
            sp.GetRequiredService<IHttpClientFactory>().CreateClient("CtuApi"));

        builder.Services.AddSingleton<FirebaseService>();
        builder.Services.AddSingleton<BookApiService>();
        builder.Services.AddSingleton<App>();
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
                // Inicializace Firebase pro Android
                Firebase.FirebaseApp.InitializeApp(activity);
            }));
        });

        // Registrace samotné služby notifikací
        builder.Services.AddSingleton(CrossFirebaseCloudMessaging.Current);
        return builder;
    }
}