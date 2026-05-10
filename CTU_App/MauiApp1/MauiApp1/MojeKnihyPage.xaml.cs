using CtuApp.Services;

namespace CtuApp;

public partial class MojeKnihyPage : ContentPage
{
    private readonly BookApiService _bookApiService;
    private CancellationTokenSource _searchCancellationTokenSource;

    // Zatím falešná data pro tvojí poličku
    private List<Models.Book> _allMyBooks = new();

    public MojeKnihyPage(BookApiService bookApiService)
    {
        InitializeComponent();
        _bookApiService = bookApiService;
    }
    protected override async void OnAppearing()
    {
        base.OnAppearing();

        try
        {
            var mySavedBooks = await _bookApiService.GetTbrListAsync();

            if (mySavedBooks != null)
            {
                _allMyBooks = mySavedBooks;

                if (string.IsNullOrWhiteSpace(BookSearchEntry.Text))
                {
                    // MAUI vyžaduje, aby změny UI probíhaly na hlavním vlákně
                    MainThread.BeginInvokeOnMainThread(() =>
                    {
                        MyBooksCollection.ItemsSource = null;
                        MyBooksCollection.ItemsSource = _allMyBooks;
                    });
                }
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Kritická chyba v OnAppearing: {ex.Message}");
        }
    }

    private async void OnSearchTextChanged(object sender, TextChangedEventArgs e)
    {
        _searchCancellationTokenSource?.Cancel();
        _searchCancellationTokenSource = new CancellationTokenSource();
        var token = _searchCancellationTokenSource.Token;

        string searchText = e.NewTextValue?.Trim().ToLower() ?? string.Empty;

        // BOD 2: Tvoje knihy zůstávají VŽDY viditelné a filtrují se
        LocalBooksLabel.IsVisible = true;
        MyBooksCollection.IsVisible = true;

        if (string.IsNullOrWhiteSpace(searchText))
        {
            MyBooksCollection.ItemsSource = _allMyBooks;
            MyBooksCollection.MaximumHeightRequest = double.PositiveInfinity;
            ContentGrid.RowDefinitions[1].Height = new GridLength(1, GridUnitType.Star);

            GlobalResultsLabel.IsVisible = false;
            GlobalSearchCollection.IsVisible = false;
            NotFoundSection.IsVisible = false;
            return;
        }

        // Lokální filtr
        var filteredLocal = _allMyBooks.Where(b => b.Title.ToLower().Contains(searchText)).ToList();
        MyBooksCollection.ItemsSource = filteredLocal;
        MyBooksCollection.MaximumHeightRequest = 310;
        ContentGrid.RowDefinitions[1].Height = GridLength.Auto;

        if (searchText.Length > 2)
        {
            try
            {
                await Task.Delay(500, token);
                await PerformGlobalSearch(searchText, token);
            }
            catch (TaskCanceledException) { }
        }
    }
    private async void OnSearchButtonPressed(object sender, EventArgs e)
    {

        string query = BookSearchEntry.Text?.Trim() ?? string.Empty;
        if (!string.IsNullOrWhiteSpace(query))
        {
            await PerformGlobalSearch(query, CancellationToken.None);
        }
    }

    private async Task PerformGlobalSearch(string query, CancellationToken token)
    {
        var result = await _bookApiService.SearchBooksAsync(query);

        if (!token.IsCancellationRequested)
        {
            var myBookIds = _allMyBooks.Select(b => b.Id).ToHashSet();

            // newBooks jsou ty, které přišly z DB, ale ještě je nemáš v poličce
            var newBooks = result.Where(b => !myBookIds.Contains(b.Id)).ToList();

            MainThread.BeginInvokeOnMainThread(() =>
            {
                bool existsInDb = result.Any();      // Zda vůbec DB něco našla
                bool hasNewBooks = newBooks.Any();   // Zda DB našla něco, co ještě nemáš

                GlobalResultsLabel.IsVisible = existsInDb;
                GlobalSearchCollection.ItemsSource = newBooks;
                GlobalSearchCollection.IsVisible = hasNewBooks;

                if (!existsInDb)
                {
                    // V DB fakt nic není (ani "To", ani "Město")
                    NotFoundLabel.Text = "Tato kniha není v databázi";
                    NotFoundSection.IsVisible = true;
                    ReportButton.IsVisible = true;
                    ContentGrid.RowDefinitions[3].Height = GridLength.Auto;
                }
                else if (existsInDb && !hasNewBooks)
                {
                    // V DB to je, ale všechny výsledky už máš v poličce
                    NotFoundLabel.Text = "Hledané knihy už máš v poličce nahoře";
                    NotFoundSection.IsVisible = true;
                    ReportButton.IsVisible = false; // Není co nahlašovat
                    ContentGrid.RowDefinitions[3].Height = GridLength.Auto;
                }
                else
                {
                    // Běžný stav - ukážeme výsledky
                    NotFoundSection.IsVisible = false;
                    ContentGrid.RowDefinitions[3].Height = new GridLength(1, GridUnitType.Star);
                }
            });
        }
    }

    private async void OnAddBookClicked(object sender, EventArgs e)
    {
        var button = sender as Button;
        var selectedBook = button?.CommandParameter as Models.Book;

        if (selectedBook == null)
        {
            return;
        }

        button.IsEnabled = false;

        var success = await _bookApiService.AddToTbrAsync(selectedBook.Id);

        if (success)
        {
            _allMyBooks.Add(selectedBook);

            var currentSearch = BookSearchEntry.Text?.Trim().ToLower() ?? string.Empty;
            MyBooksCollection.ItemsSource = _allMyBooks.Where(b => b.Title.ToLower().Contains(currentSearch)).ToList();

            var currentGlobal = (IEnumerable<Models.Book>)GlobalSearchCollection.ItemsSource;
            var updatedGlobal = currentGlobal.Where(b => b.Id != selectedBook.Id).ToList();
            GlobalSearchCollection.ItemsSource = updatedGlobal;

            if (!updatedGlobal.Any())
            {
                GlobalResultsLabel.IsVisible = false;
                GlobalSearchCollection.IsVisible = false;
                ContentGrid.RowDefinitions[3].Height = new GridLength(0);
            }
        }
        else
        {
            button.IsEnabled = true;
        }
    }

    private async void OnStatusChanged(object sender, EventArgs e)
    {
        var picker = sender as Picker;
        var book = picker?.BindingContext as Models.Book;

        if (book == null || picker.SelectedIndex < 0)
        {
            return;
        }

        // ZÁCHRANA: Pokud se index v Pickeru shoduje s tím, co má kniha v paměti,
        // znamená to, že MAUI jen poprvé vykresluje kartu. Ignorujeme to.
        if (book.StatusIndex == picker.SelectedIndex)
        {
            return;
        }

        // Pokud to prošlo sem, uživatel skutečně ručně změnil hodnotu.
        // Uložíme ji do paměti...
        book.StatusIndex = picker.SelectedIndex;

        // ... a pošleme na backend.
        bool success = await _bookApiService.UpdateStatusAsync(book.Id, picker.SelectedIndex);

        if (!success)
        {
            await DisplayAlert("Chyba", "Nepodařilo se uložit status knihy na server.", "OK");
        }
    }

    // Prázdná metoda pro budoucí nahlášení
    private async void OnReportBookClicked(object sender, EventArgs e)
    {
        string missingBook = BookSearchEntry.Text;
        await DisplayAlert("Nahlášeno", $"Díky, knihu '{missingBook}' prověříme.", "OK");
    }

    // --- Navigace ---
    private async void OnMapButtonClicked(object sender, EventArgs e)
    {
        await Shell.Current.GoToAsync("//MapPage");
    }

    private async void OnHomeButtonClicked(object sender, EventArgs e)
    {
        await Shell.Current.GoToAsync("//MainPage");
    }

    private async void OnBookDatingButtonClicked(object sender, EventArgs e)
    {
        await Shell.Current.GoToAsync("//BookDatingPage");
    }

    private void OnMojeKnihyButtonClicked(object sender, EventArgs e)
    {
    }
}