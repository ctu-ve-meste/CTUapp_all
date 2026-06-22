namespace CtuApp.Controls;

public partial class BottomNavBar : ContentView
{
    // Registrace BindableProperty pro MAUI engine
    public static readonly BindableProperty ActiveTabIndexProperty =
        BindableProperty.Create(nameof(ActiveTabIndex), typeof(int), typeof(BottomNavBar), 0);

    // Klasická C# property jako obálka
    public int ActiveTabIndex
    {
        get => (int)GetValue(ActiveTabIndexProperty);
        set => SetValue(ActiveTabIndexProperty, value);
    }
    public BottomNavBar()
    {
        InitializeComponent(); // Toto propojuje C# s XAML, nesmí chybět
    }

    private async void OnMapButtonClicked(object sender, EventArgs e) => await Shell.Current.GoToAsync("//MapPage");
    private async void OnHomeButtonClicked(object sender, EventArgs e) => await Shell.Current.GoToAsync("//MainPage");
    private async void OnBookDatingButtonClicked(object sender, EventArgs e) => await Shell.Current.GoToAsync("//BookDatingPage");
    private async void OnMojeKnihyButtonClicked(object sender, EventArgs e) => await Shell.Current.GoToAsync("//MojeKnihyPage");
    private async void OnSettingsButtonClicked(object sender, EventArgs e) => await Shell.Current.GoToAsync("//SettingsPage");
}