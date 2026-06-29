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
    private const string TutorialKey = "HasSeenDatingTutorial";

    private static Dictionary<int, byte[]> _memoryCoversCache = new();
    private static readonly HttpClient _sharedClient = new HttpClient();

    public BookDatingPage(BookApiService apiService)
    {
        InitializeComponent();
        _apiService = apiService;
        LoadSwipedHistory();
        InitTutorial();
    }

    // ── Tutorial ──────────────────────────────────────────────────────────────

    private void InitTutorial()
    {
        bool hasSeen = Preferences.Get(TutorialKey, false);
        TutorialOverlay.IsVisible = !hasSeen;
    }

    private void OnTutorialDismissed(object? sender, EventArgs e)
    {
        Preferences.Set(TutorialKey, true);
        TutorialOverlay.IsVisible = false;
    }

    // ── Swiped-history persistence ────────────────────────────────────────────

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

    // ── Lifecycle ─────────────────────────────────────────────────────────────

    protected override async void OnAppearing()
    {
        base.OnAppearing();

        // Ošetření nového dne pro statickou paměť
        if (_batchDate.Date < DateTime.Today)
        {
            _isBatchLoaded = false;
            _activeBooks.Clear();
            _batchDate = DateTime.Today;
            _memoryCoversCache.Clear();
        }

        await LoadBooks();
    }

    // ── Book loading ──────────────────────────────────────────────────────────

    private async Task LoadBooks(bool isRefresh = false)
    {
        if (isRefresh)
        {
            _isBatchLoaded = false;
            _activeBooks.Clear();
            _memoryCoversCache.Clear();
            MainThread.BeginInvokeOnMainThread(() => CardStackGrid.Children.Clear());
        }

        if (_isBatchLoaded)
        {
            if (CardStackGrid.Children.Count == 0 && _activeBooks.Any())
            {
                await RenderCards();
            }
            else if (CardStackGrid.Children.Count == 0 && !_activeBooks.Any())
            {
                ShowEmptyState(null);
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
                _isBatchLoaded = true;
                ShowEmptyState("Z této várky už jsi všechno viděl. Zkus kliknout na Refresh znovu.");
                return;
            }

            var rnd = new Random();
            _activeBooks = filtered.OrderBy(x => rnd.Next()).Take(15).ToList();
            await PreloadCoversToMemoryAsync(_activeBooks);
            _isBatchLoaded = true;

            await RenderCards();
        }
        catch (Exception ex)
        {
            ShowEmptyState($"Chyba: {ex.Message}");
        }
    }

    private async Task PreloadCoversToMemoryAsync(List<Book> books)
    {
        var tasks = books.Select(async book =>
        {
            if (book.DisplayCover == "no_cover.png") return;

            try
            {
                var bytes = await _sharedClient.GetByteArrayAsync(book.DisplayCover);
                lock (_memoryCoversCache)
                {
                    _memoryCoversCache[book.Id] = bytes;
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Nelze stáhnout obálku do RAM (ID: {book.Id}): {ex.Message}");
            }
        });

        await Task.WhenAll(tasks);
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

            for (int i = 0; i < _activeBooks.Count; i++)
            {
                var card = CreateCard(_activeBooks[i]);
                card.ZIndex = _activeBooks.Count - i;
                CardStackGrid.Children.Add(card);
            }
        });

        await Task.Delay(500);

        MainThread.BeginInvokeOnMainThread(() =>
        {
            LoadingIndicator.IsRunning = false;
            LoadingIndicator.IsVisible = false;
            CardStackGrid.IsVisible = true;
        });
    }

    // ── Swipe logic ───────────────────────────────────────────────────────────

    private async void SwipeCard(Border card, bool liked)
    {
        var book = (Book)card.BindingContext;
        SaveSwipe(book.Id);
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

    // ── Card factory ──────────────────────────────────────────────────────────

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

        // ── Cover image ────────────────────────────────────────────────────────
        ImageSource imageSource;
        if (_memoryCoversCache.TryGetValue(book.Id, out var imageBytes))
        {
            imageSource = ImageSource.FromStream(() => new MemoryStream(imageBytes));
        }
        else
        {
            imageSource = ImageSource.FromUri(new Uri(book.DisplayCover));
        }

        var image = new Image { Source = imageSource, Aspect = Aspect.AspectFill };
        grid.Children.Add(image);

        // ── Dark gradient scrim ────────────────────────────────────────────────
        var overlay = new BoxView
        {
            VerticalOptions = LayoutOptions.End,
            HeightRequest = 220,
            Background = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0),
                EndPoint = new Point(0, 1),
                GradientStops = new GradientStopCollection
                {
                    new GradientStop { Color = Colors.Transparent,          Offset = 0f   },
                    new GradientStop { Color = Color.FromArgb("#CC000000"), Offset = 0.2f },
                    new GradientStop { Color = Colors.Black,                Offset = 1f   }
                }
            }
        };
        grid.Children.Add(overlay);

        // ── Text block ─────────────────────────────────────────────────────────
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
            TextColor = Color.FromArgb("#FFFFFF"),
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
            TextColor = Color.FromArgb("#A9A9A9"),
            MaxLines = 3,
            LineBreakMode = LineBreakMode.TailTruncation
        };

        textStack.Children.Add(titleLabel);
        textStack.Children.Add(authorLabel);
        textStack.Children.Add(descLabel);
        grid.Children.Add(textStack);

        // ── STAMP: "CHCI ČÍST" (green, top-left, tilted left) ─────────────────
        // Opacity starts at 0; PanUpdated drives it based on rightward swipe.
        // ── STAMP: "CHCI ČÍST" (green, top-left, tilted left) ─────────────────
        var likeStamp = new Border
        {
            HorizontalOptions = LayoutOptions.Start,
            VerticalOptions = LayoutOptions.Start,
            Margin = new Thickness(30, 60, 0, 0), // Posunuto níže a více do středu
            BackgroundColor = Colors.Transparent,
            Stroke = Color.FromArgb("#4CAF50"),
            StrokeThickness = 6, // Tlustší rámeček
            Rotation = -15,
            Opacity = 0,
            InputTransparent = true,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = new CornerRadius(10) }
        };
        likeStamp.Content = new Label
        {
            Text = "CHCI ČÍST",
            FontFamily = "BricolageBold",
            FontSize = 36, // Mnohem větší text
            TextColor = Color.FromArgb("#4CAF50"),
            Margin = new Thickness(16, 8) // Větší mezera mezi textem a rámečkem
        };
        grid.Children.Add(likeStamp);

        // ── STAMP: "ZAHODIT" (red, top-right, tilted right) ───────────────────
        var nopeStamp = new Border
        {
            HorizontalOptions = LayoutOptions.End,
            VerticalOptions = LayoutOptions.Start,
            Margin = new Thickness(0, 60, 30, 0), // Posunuto níže a více do středu
            BackgroundColor = Colors.Transparent,
            Stroke = Color.FromArgb("#FF6B6B"),
            StrokeThickness = 6, // Tlustší rámeček
            Rotation = 15,
            Opacity = 0,
            InputTransparent = true,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = new CornerRadius(10) }
        };
        nopeStamp.Content = new Label
        {
            Text = "ZAHODIT",
            FontFamily = "BricolageBold",
            FontSize = 36, // Mnohem větší text
            TextColor = Color.FromArgb("#FF6B6B"),
            Margin = new Thickness(16, 8)
        };
        grid.Children.Add(nopeStamp);

        border.Content = grid;

        // Store stamp references in the card's tag so OnPanUpdated can reach them
        // We use a simple tuple via the AutomationId trick — instead we'll use
        // the Tag property via a tiny wrapper object.
        border.AutomationId = $"card_{book.Id}";
        // We attach the stamps directly via the card's resources dictionary for
        // reliable retrieval without reflection.
        border.Resources = new ResourceDictionary
        {
            { "LikeStamp", likeStamp },
            { "NopeStamp", nopeStamp }
        };

        // ── Gestures ───────────────────────────────────────────────────────────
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

    // ── Pan handler ───────────────────────────────────────────────────────────

    // Threshold at which stamps reach full opacity (matches swipe-commit threshold of 80pt).
    private const double StampFullOpacityAt = 120.0;

    private void OnPanUpdated(object sender, PanUpdatedEventArgs e)
    {
        var card = (Border)sender;

        // Retrieve stamps attached during card creation
        Border? likeStamp = null;
        Border? nopeStamp = null;
        if (card.Resources.TryGetValue("LikeStamp", out var ls)) likeStamp = ls as Border;
        if (card.Resources.TryGetValue("NopeStamp", out var ns)) nopeStamp = ns as Border;

        switch (e.StatusType)
        {
            case GestureStatus.Running:
                card.TranslationX = e.TotalX;
                card.TranslationY = e.TotalY;
                card.Rotation = e.TotalX * 0.05;

                double absX = Math.Abs(e.TotalX);
                card.Opacity = Math.Max(0.5, 1 - (absX / 500));

                // Drive stamp opacities — only the relevant stamp fades in,
                // the other is kept at 0 so they never overlap.
                double stampOpacity = Math.Clamp(absX / StampFullOpacityAt, 0, 1);

                if (likeStamp != null)
                    likeStamp.Opacity = e.TotalX > 0 ? stampOpacity : 0;

                if (nopeStamp != null)
                    nopeStamp.Opacity = e.TotalX < 0 ? stampOpacity : 0;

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
                    // Snap back — reset everything including stamps
                    card.TranslateTo(0, 0, 200, Easing.SpringOut);
                    card.RotateTo(0, 200, Easing.SpringOut);
                    card.FadeTo(1, 200);

                    if (likeStamp != null) likeStamp.Opacity = 0;
                    if (nopeStamp != null) nopeStamp.Opacity = 0;
                }
                break;
        }
    }

    // ── Refresh button ────────────────────────────────────────────────────────

    private async void OnRefreshBooksClicked(object sender, EventArgs e)
    {
        if (sender is ImageButton btn) btn.IsEnabled = false;

        await LoadBooks(isRefresh: true);

        if (sender is ImageButton btn2) btn2.IsEnabled = true;
    }
}
