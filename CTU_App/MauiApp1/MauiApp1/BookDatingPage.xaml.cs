using CtuApp.Services;
using System.Threading.Tasks;
using CtuApp.Models;
namespace CtuApp;

public partial class BookDatingPage : ContentPage
{
    private readonly BookApiService _bookApiService;
    private CancellationTokenSource _searchCancellationTokenSource;

    public BookDatingPage(BookApiService bookApiService)
    {
        InitializeComponent();
        _bookApiService = bookApiService;
    }
    private async void OnSearchTextChanged(object sender, TextChangedEventArgs e)
    {
        _searchCancellationTokenSource?.Cancel();
        _searchCancellationTokenSource = new CancellationTokenSource();
        var token = _searchCancellationTokenSource.Token;

        try
        {
            await Task.Delay(500, token);

            // Trim() PŘED kontrolou délky – ne až v SearchBooksAsync.
            // Původně "Harry " (6 znaků) prošlo podmínkou > 2, triggernulo
            // nový request a zrušilo předchozí výsledky "Harry".
            string query = e.NewTextValue?.Trim() ?? string.Empty;

            if (query.Length > 2)
            {
                var result = await _bookApiService.SearchBooksAsync(query);

                if (!token.IsCancellationRequested)
                {
                    SearchResultsList.ItemsSource = result;
                    ResultOverlay.IsVisible = result.Count > 0;
                }
            }
            else
            {
                ResultOverlay.IsVisible = false;
            }
        }
        catch (TaskCanceledException)
        {
            // Normální chování při rychlém psaní.
        }
    }
    private async void OnSearchButtonPressed(object sender, EventArgs e)
    {
        try
        {
            string query = SearchBar.Text;

            if (!string.IsNullOrWhiteSpace(query))
            {
                var result = await _bookApiService.SearchBooksAsync(query);

                SearchResultsList.ItemsSource = result;
                ResultOverlay.IsVisible = true;
            }
        }
        catch (TaskCanceledException)
        {
            ResultOverlay.IsVisible = false;
        }
    }
    private void OnBookSelected(object sender, SelectionChangedEventArgs e)
    {
        var selectedBook = e.CurrentSelection.FirstOrDefault() as BookItem;
        if (selectedBook == null) return;
        
        ((CollectionView)sender).SelectedItem = null;
        ResultOverlay.IsVisible = false;
        
        BookTitle.Text = selectedBook.VolumeInfo.Title;
        if (selectedBook.VolumeInfo.Authors != null && selectedBook.VolumeInfo.Authors.Any())
        {
            // Toto udělá "Autor 1, Autor 2" automaticky a bezpečně
            BookAuthors.Text = string.Join(", ", selectedBook.VolumeInfo.Authors);
        }
        else
        {
            BookAuthors.Text = "Neznámý autor";
        }
        BookDescription.Text = selectedBook.VolumeInfo.Description;
        BookPageCount.Text = selectedBook.VolumeInfo.PageCount.ToString();
        BookThubnail.Source = selectedBook.VolumeInfo.ImageLinks.Thumbnail;
    }
    private async void OnMapButtonClicked(object sender, EventArgs e)
    {
        await Shell.Current.GoToAsync(nameof(MapPage));
    }
    private async void OnHomeButtonClicked(object sender, EventArgs e)
    {
        await Shell.Current.GoToAsync(".."); // Skočí o úroveň zpět v Shellu
    }
    private void OnBookDatingButtonClicked(object sender, EventArgs e)
    {
    }
}