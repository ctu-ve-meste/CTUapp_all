using CtuApp.Services;
using System.Threading.Tasks;
using CtuApp.Models;
namespace CtuApp;

public partial class BookDatingPage : ContentPage
{
    private readonly BookApiService _bookApiService;
    private CancellationTokenSource _searchCancellationTokenSource;
    private Models.Book _currentDetailedBook;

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
    // V metodě OnBookSelected nebo kdekoli vypisuješ data:
    private async void OnBookSelected(object sender, SelectionChangedEventArgs e)
    {
        var basicBook = e.CurrentSelection.FirstOrDefault() as Models.Book;
        if (basicBook == null) return;

        var detailedBook = await _bookApiService.GetBookDetailAsync(basicBook.Id);
        if (detailedBook == null) return;

        // 2. ULOŽ SI KNIHU PRO POZDĚJŠÍ POUŽITÍ V TLAČÍTKU
        _currentDetailedBook = detailedBook;

        ((CollectionView)sender).SelectedItem = null;
        ResultOverlay.IsVisible = false;

        BookTitle.Text = detailedBook.Title;
        BookAuthors.Text = detailedBook.AuthorNames;
        BookDescription.Text = detailedBook.DisplayDescription;
        BookThubnail.Source = detailedBook.DisplayCover;
    }
    private async void OnAddToTbrClicked(object sender, EventArgs e)
    {
        // 3. TEĎ UŽ TLAČÍTKO VIDÍ NA _currentDetailedBook
        if (_currentDetailedBook == null) return;

        var success = await _bookApiService.AddToTbrAsync(_currentDetailedBook.Id);

        if (success)
        {
            await DisplayAlert("Uloženo", $"{_currentDetailedBook.Title} je v tvém seznamu.", "Super");
        }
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