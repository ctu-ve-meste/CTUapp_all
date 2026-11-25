namespace CtuApp.Services;

/// <summary>
/// Zapisuje neošetřené výjimky do systémového logu zařízení (logcat, tag „CtuApp“), aby šel pád
/// diagnostikovat i v Release buildu a bez Sentry: <c>adb logcat -s CtuApp</c>.
/// Nic se neodesílá ani neukládá mimo systémový log; výjimka se dál chová stejně (aplikace spadne jako dřív).
/// </summary>
public static class CrashLog
{
    public const string Tag = "CtuApp";
    private static bool _registered;

    public static void Register()
    {
        if (_registered) return;
        _registered = true;

        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            Write("AppDomain.UnhandledException", e.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, e) =>
            Write("TaskScheduler.UnobservedTaskException", e.Exception);
#if ANDROID
        Android.Runtime.AndroidEnvironment.UnhandledExceptionRaiser += (_, e) =>
            Write("AndroidEnvironment.UnhandledExceptionRaiser", e.Exception);
#endif
    }

    public static void Write(string source, Exception? ex)
    {
        if (ex == null) return;
        var text = $"[{source}] {ex}";
        try
        {
#if ANDROID
            Android.Util.Log.Error(Tag, text);
#else
            System.Diagnostics.Debug.WriteLine(text);
#endif
        }
        catch
        {
            // logování nesmí samo shodit aplikaci
        }
    }
}
