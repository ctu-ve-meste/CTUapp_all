using Android.Content;
using CtuApp.Services;
using CtuApp.Controls;
using CtuApp.Resources.Strings;
using System.Collections.ObjectModel;

namespace CtuApp;

public partial class MojeKnihyPage : TabRootPage
{
    private readonly BookApiService _bookApiService;
    private readonly DataCache _dataCache;
    private CancellationTokenSource _searchCancellationTokenSource;

    // Master list — never modified by filtering; only by add/remove operations
    private List<Models.Book> _allMyBooks = new();

    // The collection actually bound to MyBooksCollection
    private ObservableCollection<Models.Book> _displayedBooks = new();

    // -1 = All, 0 = Chci si přečíst, 1 = Právě čtu, 2 = Přečteno
    private int _activeFilterIndex = -1;

    // true po prvním úspěšném načtení poličky ze serveru
    private bool _shelfLoaded;
    // true, když se polička nenačetla a nemáme ani starší data (server nedostupný / bez sítě)
    private bool _shelfLoadFailed;
    private bool _shelfLoading;

    public MojeKnihyPage(BookApiService bookApiService, DataCache dataCache)
    {
        InitializeComponent();
        _bookApiService = bookApiService;
        _dataCache = dataCache;
        MyBooksCollection.ItemsSource = _displayedBooks;
    }

    // ══════════════════════════════════════════════════════════════════
    // Lifecycle
    // ══════════════════════════════════════════════════════════════════

    protected override async void OnAppearing()
    {
        base.OnAppearing();

        // Tutoriál hned (jen Preferences), ne až po načtení poličky ze sítě
        TutorialOverlay.IsVisible = !Preferences.Get("HasSeenLibraryTutorial", false);

        // Čerstvá data z cache (přepnutí záložek během pár minut) → jen překreslit, bez sítě
        if (_dataCache.TryGetFresh<List<Models.Book>>(DataCache.ShelfKey, out var fresh) && fresh != null)
        {
            ShowShelf(fresh);
            SetShelfLoading(false);
            UpdateEmptyShelf();
            return;
        }

        // Starší data ukázat hned a obnovit na pozadí (polička po návratu z detailu, po TTL)
        var stale = _dataCache.GetAny<List<Models.Book>>(DataCache.ShelfKey);
        if (stale != null) ShowShelf(stale);

        if (_shelfLoading) return;
        _shelfLoading = true;
        SetShelfLoading(true);
        try
        {
            var mySavedBooks = await _bookApiService.GetTbrListAsync();
            if (mySavedBooks != null)
            {
                _dataCache.Set(DataCache.ShelfKey, mySavedBooks);
                _shelfLoadFailed = false;
                ShowShelf(mySavedBooks);
            }
            else
            {
                _shelfLoadFailed = !_shelfLoaded;
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Kritická chyba v OnAppearing: {ex.Message}");
            _shelfLoadFailed = !_shelfLoaded;
        }
        finally
        {
            _shelfLoading = false;
            SetShelfLoading(false);
        }
        UpdateEmptyShelf();
    }

    private void ShowShelf(List<Models.Book> books)
    {
        _shelfLoaded = true;
        _allMyBooks = books;
        if (string.IsNullOrWhiteSpace(BookSearchEntry.Text))
            ApplyFilter(_activeFilterIndex);
    }

    private void SetShelfLoading(bool loading)
    {
        ShelfLoading.IsRunning = loading;
        ShelfLoading.IsVisible = loading;
    }

    private void OnTutorialDismissed(object sender, EventArgs e)
    {
        Preferences.Set("HasSeenLibraryTutorial", true);
        TutorialOverlay.IsVisible = false;
    }

    // ══════════════════════════════════════════════════════════════════
    // Filter chips
    // ══════════════════════════════════════════════════════════════════

    private void OnFilterChipTapped(object sender, TappedEventArgs e)
    {
        if (e.Parameter is not string paramStr || !int.TryParse(paramStr, out int filterIndex))
            return;

        _activeFilterIndex = filterIndex;
        UpdateChipVisuals(filterIndex);
        ApplyFilter(filterIndex);
    }
    private void UpdateChipVisuals(int activeIndex)
    {
        ChipAll.IsSelected = activeIndex == -1;
        ChipWantToRead.IsSelected = activeIndex == 0;
        ChipReading.IsSelected = activeIndex == 1;
        ChipRead.IsSelected = activeIndex == 2;
    }

    // Prázdná polička / prázdný filtr (jen když se nehledá)
    private void UpdateEmptyShelf()
    {
        bool searching = !string.IsNullOrWhiteSpace(BookSearchEntry.Text);
        bool empty = (_shelfLoaded || _shelfLoadFailed) && _displayedBooks.Count == 0 && !searching && !ShelfLoading.IsRunning;
        EmptyShelf.IsVisible = empty;
        if (!empty) return;

        if (_shelfLoadFailed && _allMyBooks.Count == 0)
        {
            // server nedostupný nebo bez sítě – netvrdíme, že je polička prázdná
            EmptyShelf.Title = AppResources.Shelf_LoadFailedTitle;
            EmptyShelf.Text = AppResources.Shelf_LoadFailedText;
        }
        else if (_allMyBooks.Count == 0)
        {
            EmptyShelf.Title = AppResources.Shelf_EmptyTitle;
            EmptyShelf.Text = AppResources.Shelf_EmptyText;
        }
        else
        {
            EmptyShelf.Title = AppResources.Shelf_FilterEmptyTitle;
            EmptyShelf.Text = AppResources.Shelf_FilterEmptyText;
        }
    }

    private void ApplyFilter(int filterIndex)
    {
        string searchText = BookSearchEntry.Text?.Trim().ToLower() ?? string.Empty;

        IEnumerable<Models.Book> filtered = filterIndex == -1
            ? _allMyBooks
            : _allMyBooks.Where(b => b.StatusIndex == filterIndex);

        if (!string.IsNullOrWhiteSpace(searchText))
            filtered = filtered.Where(b =>
                b.Title.ToLower().Contains(searchText) ||
                (b.AuthorNames != null && b.AuthorNames.ToLower().Contains(searchText)));

        _displayedBooks.Clear();
        foreach (var book in filtered)
            _displayedBooks.Add(book);
        UpdateEmptyShelf();
    }

    // ══════════════════════════════════════════════════════════════════
    // Search
    // ══════════════════════════════════════════════════════════════════

    private async void OnSearchTextChanged(object sender, TextChangedEventArgs e)
    {
        _searchCancellationTokenSource?.Cancel();
        _searchCancellationTokenSource?.Dispose();
        _searchCancellationTokenSource = new CancellationTokenSource();
        var token = _searchCancellationTokenSource.Token;

        string searchText = e.NewTextValue?.Trim().ToLower() ?? string.Empty;

        LocalBooksLabel.IsVisible = true;
        MyBooksCollection.IsVisible = true;

        if (string.IsNullOrWhiteSpace(searchText))
        {
            // Reset to full filtered list (no search term)
            ApplyFilter(_activeFilterIndex);
            MyBooksCollection.MaximumHeightRequest = double.PositiveInfinity;
            ContentGrid.RowDefinitions[1].Height = new GridLength(1, GridUnitType.Star);

            GlobalResultsLabel.IsVisible = false;
            GlobalSearchCollection.IsVisible = false;
            NotFoundSection.IsVisible = false;
            return;
        }

        // Apply search on top of current status filter
        ApplyFilter(_activeFilterIndex);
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
            try
            {
                await PerformGlobalSearch(query, CancellationToken.None);
            }
            catch (TaskCanceledException)
            {
                // Požadavek vypršel (HttpClient.Timeout) nebo byl zrušen - chyba už byla nahlášena v SearchBooksAsync.
            }
        }
    }

    private async Task PerformGlobalSearch(string query, CancellationToken token)
    {
        if (query.Length > 100)
        {
            MainThread.BeginInvokeOnMainThread(() =>
            {
                GlobalResultsLabel.IsVisible = false;
                GlobalSearchCollection.IsVisible = false;
                NotFoundLabel.Text = "Hledaný výraz je příliš dlouhý (maximum je 100 znaků).";
                NotFoundSection.IsVisible = true;
                ReportButton.IsVisible = false;
                ContentGrid.RowDefinitions[3].Height = GridLength.Auto;
            });
            return;
        }

        var cleanQuery = query.Replace("%", "").Replace("_", "").Trim();
        if (string.IsNullOrWhiteSpace(cleanQuery) && !string.IsNullOrWhiteSpace(query))
        {
            MainThread.BeginInvokeOnMainThread(() =>
            {
                GlobalResultsLabel.IsVisible = false;
                GlobalSearchCollection.IsVisible = false;
                NotFoundLabel.Text = "Zadejte konkrétní název. Znaky '%' a '_' slouží v databázi jako zástupné a nelze vyhledávat pouze pomocí nich.";
                NotFoundSection.IsVisible = true;
                ReportButton.IsVisible = false;
                ContentGrid.RowDefinitions[3].Height = GridLength.Auto;
            });
            return;
        }

        var result = await _bookApiService.SearchBooksAsync(query, token);

        if (!token.IsCancellationRequested)
        {
            MainThread.BeginInvokeOnMainThread(() =>
            {
                if (result == null)
                {
                    GlobalResultsLabel.IsVisible = false;
                    GlobalSearchCollection.IsVisible = false;
                    NotFoundLabel.Text = "Nelze se spojit se serverem. Zkontroluj připojení k internetu, nebo to zkus za chvíli (možná právě probíhá údržba).";
                    NotFoundSection.IsVisible = true;
                    ReportButton.IsVisible = false;
                    ContentGrid.RowDefinitions[3].Height = GridLength.Auto;
                    return;
                }

                var myBookIds = _allMyBooks.Select(b => b.Id).ToHashSet();
                var newBooks = result.Where(b => !myBookIds.Contains(b.Id)).ToList();
                foreach (var b in newBooks) b.StatusIndex = -1;

                bool existsInDb = result.Any();
                bool hasNewBooks = newBooks.Any();

                GlobalResultsLabel.IsVisible = existsInDb;
                GlobalSearchCollection.ItemsSource = newBooks;
                GlobalSearchCollection.IsVisible = hasNewBooks;

                if (!existsInDb)
                {
                    NotFoundLabel.Text = query.Contains('%') || query.Contains('_')
                        ? "Kniha nenalezena.\nTip: Znaky '%' a '_' jsou při vyhledávání ignorovány, zkuste to bez nich."
                        : "Tato kniha není v databázi.";

                    NotFoundSection.IsVisible = true;
                    ReportButton.IsVisible = true;
                    ContentGrid.RowDefinitions[3].Height = GridLength.Auto;
                }
                else if (existsInDb && !hasNewBooks)
                {
                    NotFoundLabel.Text = "Hledané knihy už máš v poličce nahoře";
                    NotFoundSection.IsVisible = true;
                    ReportButton.IsVisible = false;
                    ContentGrid.RowDefinitions[3].Height = GridLength.Auto;
                }
                else
                {
                    NotFoundSection.IsVisible = false;
                    ContentGrid.RowDefinitions[3].Height = new GridLength(1, GridUnitType.Star);
                }
            });
        }
    }

    // ══════════════════════════════════════════════════════════════════
    // Add book (from global search results)
    // ══════════════════════════════════════════════════════════════════

    private async void OnAddBookClicked(object sender, EventArgs e)
    {
        var button = sender as Button;
        var selectedBook = button?.CommandParameter as Models.Book;

        if (selectedBook == null) return;

        button.IsEnabled = false;

        var success = await _bookApiService.AddToTbrAsync(selectedBook.Id);

        if (success)
        {
            selectedBook.StatusIndex = 0; // 0 = Chci číst
            _allMyBooks.Add(selectedBook);

            // Re-apply current filter so the new book appears only if it matches
            ApplyFilter(_activeFilterIndex);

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

    // ══════════════════════════════════════════════════════════════════
    // Status picker changed
    // ══════════════════════════════════════════════════════════════════

    private async void OnStatusChanged(object sender, EventArgs e)
    {
        var picker = sender as Picker;
        var book = picker?.BindingContext as Models.Book;

        if (book == null || picker.SelectedIndex < 0) return;

        // Zabránění inicializačnímu spuštění MAUI
        if (book.StatusIndex == picker.SelectedIndex) return;

        // Pokud uživatel vybral "Odstranit z poličky" (Index 3)
        if (picker.SelectedIndex == 3)
        {
            bool confirm = await DisplayAlert("Smazat knihu?", "Opravdu chceš tuto knihu trvale odstranit z poličky?", "Smazat", "Zrušit");

            if (!confirm)
            {
                // Vrátíme picker na původní hodnotu a ukončíme
                picker.SelectedIndex = book.StatusIndex;
                return;
            }

            // Voláme Delete endpoint, ne Update
            bool deleteSuccess = await _bookApiService.RemoveFromTbrAsync(book.Id);

            if (!deleteSuccess)
            {
                await DisplayAlert("Chyba", "Nepodařilo se smazat knihu ze serveru.", "OK");
                picker.SelectedIndex = book.StatusIndex;
            }
            else
            {
                _allMyBooks.Remove(book);
                MainThread.BeginInvokeOnMainThread(() => ApplyFilter(_activeFilterIndex));
            }
            return;
        }

        // Běžná změna statusu (Chci číst, Čtu, Přečteno - Indexy 0, 1, 2)
        book.StatusIndex = picker.SelectedIndex;
        bool success = await _bookApiService.UpdateStatusAsync(book.Id, picker.SelectedIndex);

        if (!success)
        {
            await DisplayAlert("Chyba", "Nepodařilo se uložit status.", "OK");
        }
        else if (_activeFilterIndex != -1)
        {
            MainThread.BeginInvokeOnMainThread(() => ApplyFilter(_activeFilterIndex));
        }
    }

    // ══════════════════════════════════════════════════════════════════
    // Navigation
    // ══════════════════════════════════════════════════════════════════

    private async void OnBookTapped(object sender, TappedEventArgs e)
    {
        if (sender is BindableObject bindable && bindable.BindingContext is Models.Book selectedBook)
        {
            await Navigation.PushAsync(new BookDetailPage(selectedBook, _bookApiService));
        }
    }

    // ══════════════════════════════════════════════════════════════════
    // Report missing book
    // ══════════════════════════════════════════════════════════════════

    private async void OnReportBookClicked(object sender, EventArgs e)
    {
        var button = sender as Button;
        if (button != null) button.IsEnabled = false;

        string missingBook = BookSearchEntry.Text?.Trim();

        if (string.IsNullOrEmpty(missingBook))
        {
            if (button != null) button.IsEnabled = true;
            return;
        }

        bool success = await _bookApiService.ReportMissingBookAsync(missingBook);

        if (success)
        {
            await DisplayAlert("Nahlášeno", $"Díky, knihu '{missingBook}' prověříme a pokusíme se ji doplnit.", "OK");
            NotFoundSection.IsVisible = false;
            BookSearchEntry.Text = string.Empty;
        }
        else
        {
            await DisplayAlert("Chyba", "Nepodařilo se odeslat hlášení. Zkontrolujte připojení k internetu.", "OK");
        }

        if (button != null) button.IsEnabled = true;
    }
}