namespace CtuApp.Controls;

/// <summary>
/// Kořenová stránka záložky. Spodní lištu a tutoriálový překryv dodává sdílený
/// ControlTemplate "TabPageTemplate" (Resources/Styles/Templates.xaml), takže je stránky nekopírují.
/// </summary>
public class TabRootPage : ContentPage
{
    public static readonly BindableProperty ActiveTabProperty =
        BindableProperty.Create(nameof(ActiveTab), typeof(int), typeof(TabRootPage), 0);

    /// <summary>0 = Deník, 1 = Polička, 2 = Seznamka, 3 = Akce.</summary>
    public int ActiveTab
    {
        get => (int)GetValue(ActiveTabProperty);
        set => SetValue(ActiveTabProperty, value);
    }

    public static readonly BindableProperty TutorialProperty =
        BindableProperty.Create(nameof(Tutorial), typeof(View), typeof(TabRootPage));

    /// <summary>Překryv vykreslený nad obsahem i nad spodní lištou.</summary>
    public View? Tutorial
    {
        get => (View?)GetValue(TutorialProperty);
        set => SetValue(TutorialProperty, value);
    }

    public TabRootPage()
    {
        Shell.SetNavBarIsVisible(this, false);
        NavigationPage.SetHasNavigationBar(this, false);
        if (Application.Current!.Resources.TryGetValue("TabPageTemplate", out var t) && t is ControlTemplate template)
            ControlTemplate = template;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();

        // Zapamatovat poslední záložku pro studený start (AppShell.RestoreLastTab)
        if (ActiveTab >= 0 && ActiveTab < AppShell.TabRoutes.Length)
            Preferences.Set(AppShell.LastTabRouteKey, AppShell.TabRoutes[ActiveTab]);
    }
}
