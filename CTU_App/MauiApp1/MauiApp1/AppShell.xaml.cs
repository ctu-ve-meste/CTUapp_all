namespace CtuApp;

public partial class AppShell : Shell
{
    public AppShell()
    {
        InitializeComponent();
        Routing.RegisterRoute(nameof(BookDatingPage), typeof(BookDatingPage));
        Routing.RegisterRoute(nameof(MapPage), typeof(MapPage));
    }
}
