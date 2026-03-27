using CtuApp.Services;

namespace CtuApp;

public partial class BookDatingPage : ContentPage
{
    private readonly BookApiService _bookApiService;

    public BookDatingPage(BookApiService bookApiService)
    {
        InitializeComponent();
        _bookApiService = bookApiService;
    }

    private async void OnTestSearchClicked(object sender, EventArgs e)
    {
        // Pøíklad volání
        var result = await _bookApiService.SearchBooksAsync("Zaklínaè");
        SearchResult.Text = result;
        // Teï v promìnné 'result' uvidíš ten obøí JSON z Googlu
    }
    private async void OnMapButtonClicked(object sender, EventArgs e)
    {
        await Shell.Current.GoToAsync(nameof(MapPage));
    }
    private async void OnHomeButtonClicked(object sender, EventArgs e)
    {
        await Shell.Current.GoToAsync(".."); // Skoèí o úroveò zpìt v Shellu
    }
    private void OnBookDatingButtonClicked(object sender, EventArgs e)
    {
    }
}