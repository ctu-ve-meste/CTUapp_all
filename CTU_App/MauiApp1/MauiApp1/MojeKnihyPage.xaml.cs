using Android.Content;
using CtuApp.Services;
using System.Collections.ObjectModel;

namespace CtuApp;

public partial class MojeKnihyPage : ContentPage
{
    private readonly BookApiService _bookApiService;
    private CancellationTokenSource _searchCancellationTokenSource;

    // Master list — never modified by filtering; only by add/remove operations
    private List<Models.Book> _allMyBooks = new();

    // The collection actually bound to MyBooksCollection
    private ObservableCollection<Models.Book> _displayedBooks = new();

    // -1 = All, 0 = Chci si přečíst, 1 = Právě čtu, 2 = Přečteno
    private int _activeFilterIndex = -1;

    public MojeKnihyPage(BookApiService bookApiService)
    {
        InitializeComponent();
        _bookApiService = bookApiService;
        MyBooksCollection.ItemsSource = _displayedBooks;
    }

    // ══════════════════════════════════════════════════════════════════
    // Lifecycle
    // ══════════════════════════════════════════════════════════════════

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
                    MainThread.BeginInvokeOnMainThread(() =>
                    {
                        ApplyFilter(_activeFilterIndex);
                    });
                }
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Kritická chyba v OnAppearing: {ex.Message}");
        }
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

    /// <summary>
    /// Repaint all chips: the active one gets accent fill, others get surface fill + muted text.
    /// AppThemeBinding cannot be set from code, so we resolve colours manually using
    /// Application.Current.RequestedTheme.
    /// </summary>
    private void UpdateChipVisuals(int activeIndex)
    {
        bool isDark = Application.Current?.RequestedTheme == AppTheme.Dark;

        Color accentBg = (Color)Application.Current!.Resources["AccentYear3"];
        Color surfaceBg = isDark
            ? (Color)Application.Current.Resources["SurfaceDark"]
            : (Color)Application.Current.Resources["SurfaceLight"];
        Color activeText = (Color)Application.Current.Resources["BrandBlack"];
        Color inactiveText = isDark
            ? (Color)Application.Current.Resources["TextMutedDark"]
            : (Color)Application.Current.Resources["TextMutedLight"];

        // (chip border, chip label, filter index it represents)
        var chips = new (Border Border, Label Label, int Index)[]
        {
            (ChipAll,         (Label)ChipAll.Content,         -1),
            (ChipWantToRead,  ChipWantToReadLabel,             0),
            (ChipReading,     ChipReadingLabel,                1),
            (ChipRead,        ChipReadLabel,                   2),
        };

        // "Vše" chip uses BrandBlack bg + AccentYear3 text when active — intentional brand look
        bool allActive = activeIndex == -1;
        ChipAll.BackgroundColor = allActive
            ? (Color)Application.Current.Resources["BrandBlack"]
            : surfaceBg;
        ((Label)ChipAll.Content).TextColor = allActive
            ? accentBg
            : inactiveText;

        foreach (var (border, label, index) in chips.Skip(1))
        {
            bool isActive = index == activeIndex;
            border.BackgroundColor = isActive ? accentBg : surfaceBg;
            label.TextColor = isActive ? activeText : inactiveText;
        }
    }

    /// <summary>
    /// Rebuild _displayedBooks from _allMyBooks, respecting both the active status
    /// filter and whatever is currently typed in the search box.
    /// </summary>
    private void ApplyFilter(int filterIndex)
    {
        string searchText = BookSearchEntry.Text?.Trim().ToLower() ?? string.Empty;

        IEnumerable<Models.Book> filtered = filterIndex == -1
            ? _allMyBooks
            : _allMyBooks.Where(b => b.StatusIndex == filterIndex);

        if (!string.IsNullOrWhiteSpace(searchText))
            filtered = filtered.Where(b => b.Title.ToLower().Contains(searchText));

        _displayedBooks.Clear();
        foreach (var book in filtered)
            _displayedBooks.Add(book);
    }

    // ══════════════════════════════════════════════════════════════════
    // Search
    // ══════════════════════════════════════════════════════════════════

    private async void OnSearchTextChanged(object sender, TextChangedEventArgs e)
    {
        _searchCancellationTokenSource?.Cancel();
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
            await PerformGlobalSearch(query, CancellationToken.None);
        }
    }

    private async Task PerformGlobalSearch(string query, CancellationToken token)
    {
        // 1. Length check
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

        // 2. Wildcard-only guard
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

        var result = await _bookApiService.SearchBooksAsync(query);

        if (!token.IsCancellationRequested)
        {
            var myBookIds = _allMyBooks.Select(b => b.Id).ToHashSet();
            var newBooks = result.Where(b => !myBookIds.Contains(b.Id)).ToList();

            MainThread.BeginInvokeOnMainThread(() =>
            {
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

        // Guard against the initial MAUI render pass
        if (book.StatusIndex == picker.SelectedIndex) return;

        book.StatusIndex = picker.SelectedIndex;

        bool success = await _bookApiService.UpdateStatusAsync(book.Id, picker.SelectedIndex);

        if (!success)
        {
            await DisplayAlert("Chyba", "Nepodařilo se uložit status knihy na server.", "OK");
        }
        else
        {
            // If a status filter is active, the changed book may no longer belong in the
            // visible list — re-apply the filter to keep the UI consistent.
            if (_activeFilterIndex != -1)
            {
                MainThread.BeginInvokeOnMainThread(() => ApplyFilter(_activeFilterIndex));
            }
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