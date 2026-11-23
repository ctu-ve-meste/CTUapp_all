#if ANDROID
using AndroidX.Core.View;
using Microsoft.Maui.Controls;
using AGColor = Android.Graphics.Color;

namespace CtuApp.Platforms.Android;

public static class StatusBarHelper
{
    public static void ApplyTheme(AppTheme theme)
    {
        var activity = Microsoft.Maui.ApplicationModel.Platform.CurrentActivity;
        if (activity?.Window == null) return;

        bool isDark = theme == AppTheme.Dark;

        // Barvy z tokenů Colors.xaml (Bg = pozadí obrazovky, stejné pro status i navigation bar)
        var bgResource = isDark ? "BgDark" : "BgLight";

        // Fallback pro případ, že se barva nenačte
        var statusColor = AGColor.ParseColor(isDark ? "#000000" : "#FFFFFF");

        if (Application.Current!.Resources.TryGetValue(bgResource, out var bgObj) && bgObj is Color bgColor)
            statusColor = AGColor.ParseColor(bgColor.ToHex());
        var navBarColor = statusColor;

        MainThread.BeginInvokeOnMainThread(() =>
        {
            var window = activity.Window!;
            window.SetStatusBarColor(statusColor);
            window.SetNavigationBarColor(navBarColor);
            // Android 15+ (edge-to-edge) barvu lišt ignoruje a kreslí pod ně pozadí okna,
            // proto obarvíme i DecorView, jinak zůstane v tmavém motivu bílý pruh.
            window.DecorView.SetBackgroundColor(statusColor);

            var insetsController = WindowCompat.GetInsetsController(window, window.DecorView);

            // Ikony v liště (baterie, hodiny, atd.) - světlé pro tmavý režim, tmavé pro světlý
            insetsController.AppearanceLightStatusBars = !isDark;
            insetsController.AppearanceLightNavigationBars = !isDark;
        });
    }
}
#endif