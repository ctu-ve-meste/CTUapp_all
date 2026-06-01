using CtuApp.Models;
using CtuApp.Services;
using System.Text.Json;

namespace CtuApp;

public partial class BookDatingPage : ContentPage
{
    private readonly BookApiService _apiService;

    // STATICKÁ PAMĚŤ: Přežije i když MAUI stránku při přechodu přes menu zničí
    private static List<Book> _activeBooks = new();
    private static bool _isBatchLoaded = false;
    private static DateTime _batchDate = DateTime.MinValue;

    private HashSet<int> _swipedIds = new();
    private const string SwipedKey = "SwipedBooksToday";
    private const string LastDateKey = "LastSwipeDate";

    public BookDatingPage(BookApiService apiService)
    {
        InitializeComponent();
        _apiService = apiService;
        LoadSwipedHistory();
    }

    private void LoadSwipedHistory()
    {
        var lastDate = Preferences.Get(LastDateKey, DateTime.MinValue);
        if (lastDate.Date < DateTime.Today)
        {
            Preferences.Remove(SwipedKey);
            Preferences.Set(LastDateKey, DateTime.Today);
            _swipedIds = new HashSet<int>();
        }
        else
        {
            var json = Preferences.Get(SwipedKey, "[]");
            _swipedIds = JsonSerializer.Deserialize<HashSet<int>>(json) ?? new HashSet<int>();
        }
    }

    private void SaveSwipe(int id)
    {
        _swipedIds.Add(id);
        var json = JsonSerializer.Serialize(_swipedIds);
        Preferences.Set(SwipedKey, json);
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();

        // Ošetření nového dne pro statickou paměť
        if (_batchDate.Date < DateTime.Today)
        {
            _isBatchLoaded = false;
            _activeBooks.Clear();
            _batchDate = DateTime.Today;
        }

        await LoadBooks();
    }

    private async Task LoadBooks(bool isRefresh = false)
    {
        if (isRefresh)
        {
            _isBatchLoaded = false;
            _activeBooks.Clear();
            MainThread.BeginInvokeOnMainThread(() => CardStackGrid.Children.Clear());
        }

        if (_isBatchLoaded)
        {
            // Stránka byla zničena při navigaci, ale máme knihy v paměti -> znovu vykreslíme
            if (CardStackGrid.Children.Count == 0 && _activeBooks.Any())
            {
                await RenderCards();
            }
            // Nemáme žádné knihy a grid je prázdný -> uživatel to vyklikal
            else if (CardStackGrid.Children.Count == 0 && !_activeBooks.Any())
            {
                ShowEmptyState(null); // Zobrazí UI text "Pro dnes vše!"
            }
            return;
        }

        MainThread.BeginInvokeOnMainThread(() =>
        {
            EmptyStateView.IsVisible = false;
            LoadingIndicator.IsVisible = true;
            LoadingIndicator.IsRunning = true;
        });

        try
        {
            var myBooks = await _apiService.GetTbrListAsync() ?? new List<Book>();
            var myIds = myBooks.Select(b => b.Id).ToHashSet();
            var books = await _apiService.GetDatingBooksAsync();

            if (books == null || !books.Any())
            {
                ShowEmptyState("Backend neposlal žádné knihy.");
                return;
            }

            var filtered = books.Where(b => !myIds.Contains(b.Id) && !_swipedIds.Contains(b.Id)).ToList();

            if (!filtered.Any())
            {
                _isBatchLoaded = true; // Uzamkneme to, ať to necyklí do prázdna
                ShowEmptyState("Z této várky už jsi všechno viděl. Zkus kliknout na Refresh znovu.");
                return;
            }

            var rnd = new Random();
            _activeBooks = filtered.OrderBy(x => rnd.Next()).Take(15).ToList();
            _isBatchLoaded = true;

            await RenderCards();
        }
        catch (Exception ex)
        {
            ShowEmptyState($"Chyba: {ex.Message}");
        }
    }

    private void ShowEmptyState(string? alertMessage = null)
    {
        MainThread.BeginInvokeOnMainThread(async () =>
        {
            LoadingIndicator.IsRunning = false;
            LoadingIndicator.IsVisible = false;
            EmptyStateView.IsVisible = true;

            if (alertMessage != null)
                await DisplayAlert("Info", alertMessage, "OK");
        });
    }

    private async Task RenderCards()
    {
        MainThread.BeginInvokeOnMainThread(() =>
        {
            CardStackGrid.IsVisible = false;
            CardStackGrid.Children.Clear();
        });

        for (int i = _activeBooks.Count - 1; i >= 0; i--)
        {
            var card = CreateCard(_activeBooks[i]);
            MainThread.BeginInvokeOnMainThread(() => CardStackGrid.Children.Add(card));
        }

        MainThread.BeginInvokeOnMainThread(() =>
        {
            LoadingIndicator.IsRunning = false;
            LoadingIndicator.IsVisible = false;
            CardStackGrid.IsVisible = true;
        });

        await Task.CompletedTask;
    }

    private async void SwipeCard(Border card, bool liked)
    {
        var book = (Book)card.BindingContext;
        SaveSwipe(book.Id);

        // ZMĚNA: Po swipnutí knihu vymažeme i ze statické paměti
        _activeBooks.Remove(book);

        double endX = liked ? 600 : -600;

        await Task.WhenAll(
            card.TranslateTo(endX, card.TranslationY, 200, Easing.Linear),
            card.FadeTo(0, 200)
        );

        CardStackGrid.Children.Remove(card);

        if (liked)
        {
            await _apiService.AddToTbrAsync(book.Id);
        }

        if (CardStackGrid.Children.Count == 0)
        {
            MainThread.BeginInvokeOnMainThread(() => EmptyStateView.IsVisible = true);
        }
    }

    private Border CreateCard(Book book)
    {
        var border = new Border
        {
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = new CornerRadius(15) },
            StrokeThickness = 0,
            BackgroundColor = Colors.Transparent,
            BindingContext = book
        };

        var grid = new Grid();

        var image = new Image { Source = book.DisplayCover, Aspect = Aspect.AspectFill };
        grid.Children.Add(image);

        var overlay = new BoxView
        {
            VerticalOptions = LayoutOptions.End,
            HeightRequest = 200,
            Background = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0),
                EndPoint = new Point(0, 1),
                GradientStops = new GradientStopCollection
                {
                    new GradientStop { Color = Colors.Transparent, Offset = 0 },
                    new GradientStop { Color = Color.FromArgb("#CC000000"), Offset = 0.2f },
                    new GradientStop { Color = Colors.Black, Offset = 1 }
                }
            }
        };
        grid.Children.Add(overlay);

        var textStack = new VerticalStackLayout
        {
            VerticalOptions = LayoutOptions.End,
            Padding = new Thickness(20, 0, 20, 20),
            Spacing = 2
        };

        var titleLabel = new Label
        {
            Text = book.Title,
            FontFamily = "BricolageBold",
            FontSize = 24,
            TextColor = Colors.White,
            MaxLines = 2,
            LineBreakMode = LineBreakMode.TailTruncation
        };

        var authorLabel = new Label
        {
            Text = book.AuthorNames,
            FontFamily = "Merriweather",
            FontSize = 14,
            TextColor = Color.FromArgb("#D1D1D1"),
            Margin = new Thickness(0, 0, 0, 5)
        };

        var descLabel = new Label
        {
            Text = book.Description ?? "",
            TextType = TextType.Html,
            FontFamily = "Merriweather",
            FontSize = 12,
            TextColor = Color.FromArgb("#B0B0B0"),
            MaxLines = 3,
            LineBreakMode = LineBreakMode.TailTruncation
        };

        textStack.Children.Add(titleLabel);
        textStack.Children.Add(authorLabel);
        textStack.Children.Add(descLabel);

        grid.Children.Add(textStack);
        border.Content = grid;

        var tapGesture = new TapGestureRecognizer();
        tapGesture.Tapped += async (s, e) =>
        {
            await Navigation.PushAsync(new BookDetailPage(book, _apiService));
        };
        border.GestureRecognizers.Add(tapGesture);

        var panGesture = new PanGestureRecognizer();
        panGesture.PanUpdated += OnPanUpdated;
        border.GestureRecognizers.Add(panGesture);

        return border;
    }

    private void OnPanUpdated(object sender, PanUpdatedEventArgs e)
    {
        var card = (Border)sender;

        switch (e.StatusType)
        {
            case GestureStatus.Running:
                card.TranslationX = e.TotalX;
                card.TranslationY = e.TotalY;
                card.Rotation = e.TotalX * 0.05;

                double absX = Math.Abs(e.TotalX);
                card.Opacity = Math.Max(0.5, 1 - (absX / 500));
                break;

            case GestureStatus.Completed:
                if (card.TranslationX > 80)
                {
                    SwipeCard(card, true);
                }
                else if (card.TranslationX < -80)
                {
                    SwipeCard(card, false);
                }
                else
                {
                    card.TranslateTo(0, 0, 200, Easing.SpringOut);
                    card.RotateTo(0, 200, Easing.SpringOut);
                    card.FadeTo(1, 200);
                }
                break;
        }
    }

    private async void OnRefreshBooksClicked(object sender, EventArgs e)
    {
        // OPRAVA BUGU: Správné přetypování na ImageButton
        if (sender is ImageButton btn) btn.IsEnabled = false;

        await LoadBooks(isRefresh: true);

        if (sender is ImageButton btn2) btn2.IsEnabled = true;
    }

    private async void OnMapButtonClicked(object sender, EventArgs e) => await Shell.Current.GoToAsync("//MapPage");
    private async void OnHomeButtonClicked(object sender, EventArgs e) => await Shell.Current.GoToAsync("//MainPage");
    private void OnBookDatingButtonClicked(object sender, EventArgs e) { }
    private async void OnMojeKnihyButtonClicked(object sender, EventArgs e) => await Shell.Current.GoToAsync("//MojeKnihyPage");
}