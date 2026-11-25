namespace CtuApp;

public partial class AppShell : Shell
{
    /// <summary>Klíč Preferences s route poslední otevřené záložky (Denik/Policka/Seznamka/Akce).</summary>
    public const string LastTabRouteKey = "LastTabRoute";

    /// <summary>Route záložek v pořadí TabRootPage.ActiveTab (0 = Deník … 3 = Akce).</summary>
    public static readonly string[] TabRoutes = ["Denik", "Policka", "Seznamka", "Akce"];

    public AppShell()
    {
        InitializeComponent();
        RestoreLastTab();
    }

    // Po studeném startu (např. systém ukončil proces v pozadí) otevřít záložku, kde uživatel skončil
    // (bug list bod 10). Nastavuje se před prvním vykreslením, takže Deník se zbytečně nenačítá.
    private void RestoreLastTab()
    {
        try
        {
            var route = Preferences.Get(LastTabRouteKey, TabRoutes[0]);
            if (route == TabRoutes[0]) return;

            var item = Items.FirstOrDefault(i =>
                i.CurrentItem?.CurrentItem?.Route == route || i.Route == route);
            if (item != null)
                CurrentItem = item;
        }
        catch (Exception ex)
        {
            // Nikdy kvůli tomu nepadat – výchozí je Deník
            System.Diagnostics.Debug.WriteLine($"[SHELL] Obnovení záložky selhalo: {ex.Message}");
        }
    }
}
