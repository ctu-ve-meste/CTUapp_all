namespace CtuApp;

public partial class BookDatingPage : ContentPage
{

    public BookDatingPage()
    {
        InitializeComponent();
    }

    private async void OnMapButtonClicked(object sender, EventArgs e)
    {
        // Dvě lomítka říkají: "Vyčisti historii a ukaž MapPage jako hlavní stránku"
        await Shell.Current.GoToAsync("//MapPage");
    }

    private async void OnHomeButtonClicked(object sender, EventArgs e)
    {
        await Shell.Current.GoToAsync("//MainPage");
    }

    private async void OnBookDatingButtonClicked(object sender, EventArgs e)
    {

    }

    private async void OnMojeKnihyButtonClicked(object sender, EventArgs e)
    {
        await Shell.Current.GoToAsync("//MojeKnihyPage");
    }
}