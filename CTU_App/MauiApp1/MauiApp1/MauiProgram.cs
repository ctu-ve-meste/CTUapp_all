using CommunityToolkit.Maui;
using CtuApp.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Maui.LifecycleEvents;
using Plugin.Firebase.CloudMessaging;
using Plugin.LocalNotification;
namespace CtuApp;

public static class MauiProgram
{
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
        builder.Services.AddSingleton<FirebaseService>();
        builder.Services.AddSingleton<BookApiService>();
        builder.Services.AddSingleton<App>();
        builder.Services.AddTransient<BookDatingPage>();
        builder.Services.AddTransient<SettingsPage>();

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
