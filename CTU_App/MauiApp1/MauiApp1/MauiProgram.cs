using CommunityToolkit.Maui;
using CtuApp;
using Microsoft.Extensions.Logging;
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

#if DEBUG
        builder.Logging.AddDebug();
#endif

        return builder.Build();
    }
}
