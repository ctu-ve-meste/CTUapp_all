using CommunityToolkit.Maui;
using CtuApp;
using Microsoft.Extensions.Logging;
using Plugin.LocalNotification;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();

        builder
            .UseMauiApp<App>()
            .UseMauiCommunityToolkit()
            .UseMauiMaps()
            .UseLocalNotification()   // ← 📌 přidané
            .ConfigureFonts(fonts =>
            {
                fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
            });

        builder.ConfigureEssentials();

#if DEBUG
        builder.Logging.AddDebug();
#endif

        return builder.Build();
    }
}
