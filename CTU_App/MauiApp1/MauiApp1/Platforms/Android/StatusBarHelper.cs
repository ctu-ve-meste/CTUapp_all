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

        // Dynamické načtení tvých existujících barev z MAUI
        var bgResource = isDark ? "PageBgDark" : "PageBgLight";
        var navResource = isDark ? "SurfaceDark" : "SurfaceLight";

        // Fallback pro případ, že se barva nenačte
        var statusColor = AGColor.ParseColor(isDark ? "#111111" : "#F5F5F5");
        var navBarColor = AGColor.ParseColor(isDark ? "#111111" : "#FFFFFF");

        // Konverze MAUI barev do nativních Android barev
        if (Application.Current!.Resources.TryGetValue(bgResource, out var bgObj) && bgObj is Color bgColor)
            statusColor = AGColor.ParseColor(bgColor.ToHex());

        if (Application.Current!.Resources.TryGetValue(navResource, out var navObj) && navObj is Color navColor)
            navBarColor = AGColor.ParseColor(navColor.ToHex());

        MainThread.BeginInvokeOnMainThread(() =>
        {
            var window = activity.Window!;
            window.SetStatusBarColor(statusColor);
            window.SetNavigationBarColor(navBarColor);

            var insetsController = WindowCompat.GetInsetsController(window, window.DecorView);

            // Ikony v liště (baterie, hodiny, atd.) - světlé pro tmavý režim, tmavé pro světlý
            insetsController.AppearanceLightStatusBars = !isDark;
            insetsController.AppearanceLightNavigationBars = !isDark;
        });
    }
}
#endif