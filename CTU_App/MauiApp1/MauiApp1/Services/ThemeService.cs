namespace CtuApp.Services;

/// <summary>
/// Central hub for programmatic theme changes.
/// Persists the user's choice across sessions via Preferences.
/// "Podle zařízení" → AppTheme.Unspecified (index 0)
/// "Světlý"         → AppTheme.Light       (index 1)
/// "Tmavý"          → AppTheme.Dark        (index 2)
/// </summary>
public static class ThemeService
{
    private const string PreferenceKey = "UserThemePreference";

    // 0 = Unspecified/System, 1 = Light, 2 = Dark
    public static int CurrentPillIndex { get; private set; } = 0;

    public static event EventHandler<AppTheme>? ThemeChanged;

    /// <summary>
    /// Call once from App constructor (after InitializeComponent) to restore
    /// the saved theme before the first frame is drawn.
    /// </summary>
    public static void InitializeTheme()
    {
        int saved = Preferences.Get(PreferenceKey, 0);
        ApplyIndex(saved, persist: false); // already persisted
    }

    /// <summary>
    /// Apply a theme by pill index and save the preference.
    /// Called from SettingsPage when the user taps a pill.
    /// </summary>
    public static void Apply(int pillIndex)
    {
        ApplyIndex(pillIndex, persist: true);
    }

    // ── internal ────────────────────────────────────────────────────────

    private static void ApplyIndex(int index, bool persist)
    {
        CurrentPillIndex = index;

        var theme = index switch
        {
            1 => AppTheme.Light,
            2 => AppTheme.Dark,
            _ => AppTheme.Unspecified   // 0 = follow OS
        };

        Application.Current!.UserAppTheme = theme;

        if (persist)
            Preferences.Set(PreferenceKey, index);

        // Resolve actual rendered theme for platform helpers.
        // When Unspecified, use the OS preference so the status bar still gets
        // the right colour immediately without waiting for a MAUI repaint cycle.
        var resolvedTheme = theme == AppTheme.Unspecified
            ? Application.Current.RequestedTheme   // OS value
            : theme;

        ThemeChanged?.Invoke(null, resolvedTheme);
    }
}
