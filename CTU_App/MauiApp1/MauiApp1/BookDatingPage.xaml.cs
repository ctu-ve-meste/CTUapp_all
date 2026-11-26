using Sentry; // Přidáno pro jistotu, pokud by chybělo
using CtuApp.Models;
using CtuApp.Services;
using CtuApp.Controls;
using System.Text.Json;
using CtuApp.Resources.Strings;

namespace CtuApp;

public partial class BookDatingPage : TabRootPage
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
    private bool _isAnimatingSwipe = false;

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

        // Tutoriál je rozhodnutý už v konstruktoru; pojistka pro případ, že Shell stránku znovu použije
        // (rozhodnutí vždy před prvním await, tedy před načítáním knih)
        InitTutorial();

        // Ošetření nového dne pro statickou paměť
        if (_batchDate.Date < DateTime.Today)
        {
            _isBatchLoaded = false;
            _activeBooks.Clear();
            _batchDate = DateTime.Today;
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

        var transaction = SentrySdk.StartTransaction("BookDatingPage.LoadBooks", "navigation");
        SentrySdk.ConfigureScope(scope => scope.Transaction = transaction);

        try
        {
            // KNIHY Z POLIČKY UŽ JSOU ZDE ODSTRANĚNY SERVEREM
            var books = await _apiService.GetDatingBooksAsync();

            if (books == null || !books.Any())
            {
                transaction.Status = SpanStatus.Ok;
                ShowEmptyState(AppResources.Common_ServerUnreachable);
                return;
            }

            // Lokálně filtrujeme jen to, co jsme na tomto mobilu dnes reálně zahodili
            var filtered = books.Where(b => !_swipedIds.Contains(b.Id)).ToList();

            if (!filtered.Any())
            {
                _isBatchLoaded = true;
                transaction.Status = SpanStatus.Ok;
                ShowEmptyState(AppResources.Dating_BatchSeen);
                return;
            }

            var rnd = new Random();
            _activeBooks = filtered.OrderBy(x => rnd.Next()).Take(15).ToList();
            _isBatchLoaded = true;

            await RenderCards();

            transaction.Status = SpanStatus.Ok;
        }
        catch (Exception ex)
        {
            transaction.Status = SpanStatus.InternalError;
            ShowEmptyState(string.Format(AppResources.Dating_ErrorFormat, ex.Message));
        }
        finally
        {
            transaction.Finish();
        }
    }

    private void ShowEmptyState(string? alertMessage = null)
    {
        MainThread.BeginInvokeOnMainThread(async () =>
        {
            LoadingIndicator.IsRunning = false;
            LoadingIndicator.IsVisible = false;
            EmptyStateView.IsVisible = true;
            SwipeActions.IsVisible = false;

            if (alertMessage != null)
                await DisplayAlert(AppResources.Common_Info, alertMessage, AppResources.Common_Ok);
        });
    }

    private const int LookaheadCount = 2;

    private async Task RenderCards()
    {
        MainThread.BeginInvokeOnMainThread(() =>
        {
            CardStackGrid.IsVisible = false;
            CardStackGrid.Children.Clear();

            int toMaterialize = Math.Min(LookaheadCount, _activeBooks.Count);
            for (int i = 0; i < toMaterialize; i++)
            {
                var card = CreateCard(_activeBooks[i]);
                card.ZIndex = toMaterialize - i;
                CardStackGrid.Children.Add(card);
            }
        });

        await Task.Delay(200);
        MainThread.BeginInvokeOnMainThread(() =>
        {
            LoadingIndicator.IsRunning = false;
            LoadingIndicator.IsVisible = false;
            CardStackGrid.IsVisible = true;
            SwipeActions.IsVisible = CardStackGrid.Children.Count > 0;
        });
    }

    // ── Swipe logic ───────────────────────────────────────────────────────────

    private async void SwipeCard(Grid hitTarget, CardSwipeState state, bool liked)
    {
        hitTarget.InputTransparent = true;

        var book = state.Book;
        var card = state.CardVisual;

        SaveSwipe(book.Id);
        _activeBooks.Remove(book);

        double width = CardStackGrid.Width > 0 ? CardStackGrid.Width : (this.Width > 0 ? this.Width : 400);
        double endX = liked ? width * 1.6 : -width * 1.6;

        if (liked)
        {
            _ = SafeAddToTbrAsync(book.Id);
        }

        await Task.WhenAll(
            card.TranslateTo(endX, card.TranslationY, 200, Easing.Linear),
            card.FadeTo(0, 200)
        );

        CardStackGrid.Children.Remove(hitTarget);
        int stacked = CardStackGrid.Children.Count;
        if (stacked < LookaheadCount && stacked < _activeBooks.Count)
        {
            var nextCard = CreateCard(_activeBooks[stacked]);
            nextCard.ZIndex = 0;
            CardStackGrid.Children.Insert(0, nextCard);
        }
        _isAnimatingSwipe = false;

        if (CardStackGrid.Children.Count == 0)
        {
            MainThread.BeginInvokeOnMainThread(() =>
            {
                EmptyStateView.IsVisible = true;
                SwipeActions.IsVisible = false;
            });
        }
    }

    private async Task SafeAddToTbrAsync(int bookId)
    {
        try
        {
            await _apiService.AddToTbrAsync(bookId);
        }
        catch (Exception ex)
        {
            SentrySdk.CaptureException(ex);
        }
    }

    private sealed class CardSwipeState
    {
        public Border CardVisual = null!;
        public Border? LikeStamp;
        public Border? NopeStamp;
        public Book Book = null!;
        public bool IsPanActive;
    }

    // ── Card factory ──────────────────────────────────────────────────────────

    private Grid CreateCard(Book book)
    {
        var hitTarget = new Grid
        {
            BackgroundColor = Colors.Transparent,
            AutomationId = $"card_{book.Id}",
            BindingContext = book
        };

        var border = new Border
        {
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = new CornerRadius(12) },
            StrokeThickness = 1,
            Stroke = new SolidColorBrush(Theme.Fixed("Black")),
            // neprůhledné pozadí: dokud se obálka nenačte, nesmí prosvítat karta pod ní
            BackgroundColor = Color.FromArgb("#111111"),
            BindingContext = book,
            AnchorY = 2.5
        };

        var grid = new Grid();

        // zástupný motiv hřbetů, než se načte obálka (během načítání jemně pulzuje)
        var coverPlaceholder = new Label
        {
            Text = "/|||/||/||||/||/",
            FontFamily = "BricolageBold",
            FontSize = 40,
            TextColor = Color.FromArgb("#2E2E2E"),
            HorizontalOptions = LayoutOptions.Center,
            VerticalOptions = LayoutOptions.Center,
            LineBreakMode = LineBreakMode.NoWrap,
        };
        grid.Children.Add(coverPlaceholder);

        // když server obálku nevrátí, řekneme to (karta je vždy tmavá → světlý text)
        var coverUnavailable = new Label
        {
            Text = AppResources.Common_CoverUnavailable,
            FontFamily = "Merriweather",
            FontSize = 13,
            TextColor = Color.FromArgb("#C4C4C4"),
            HorizontalTextAlignment = TextAlignment.Center,
            HorizontalOptions = LayoutOptions.Center,
            VerticalOptions = LayoutOptions.Center,
            TranslationY = 44,
            IsVisible = false,
        };
        grid.Children.Add(coverUnavailable);

        var imageSource = new UriImageSource
        {
            Uri = new Uri(book.DisplayCover),
            CachingEnabled = true,
            CacheValidity = TimeSpan.FromDays(7)
        };

        var image = new Image { Source = imageSource, Aspect = Aspect.AspectFill };
        grid.Children.Add(image);
        CoverLoadingPulse.SetPlaceholder(image, coverPlaceholder);
        CoverLoadingPulse.SetFailedLabel(image, coverUnavailable);

        var overlay = new BoxView
        {
            VerticalOptions = LayoutOptions.End,
            HeightRequest = 260,
            Background = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0),
                EndPoint = new Point(0, 1),
                GradientStops = new GradientStopCollection
                {
                    new GradientStop { Color = Colors.Transparent,          Offset = 0f    },
                    new GradientStop { Color = Color.FromArgb("#D9000000"), Offset = 0.35f },
                    new GradientStop { Color = Colors.Black,                Offset = 1f    }
                }
            }
        };
        grid.Children.Add(overlay);

        var textStack = new VerticalStackLayout
        {
            VerticalOptions = LayoutOptions.End,
            Padding = new Thickness(20, 0, 20, 20),
            Spacing = 4
        };

        var titleLabel = new Label
        {
            Text = book.Title,
            FontFamily = "BricolageBold",
            FontSize = 26,
            CharacterSpacing = -0.32,
            TextColor = Colors.White,
            MaxLines = 2,
            LineBreakMode = LineBreakMode.TailTruncation
        };

        var authorLabel = new Label
        {
            Text = book.AuthorNames,
            FontFamily = "Merriweather",
            FontSize = 15,
            TextColor = Color.FromArgb("#C4C4C4"),
            Margin = new Thickness(0, 0, 0, 6)
        };

        var descLabel = new Label
        {
            Text = book.Description ?? "",
            TextType = TextType.Html,
            FontFamily = "Merriweather",
            FontSize = 13,
            TextColor = Color.FromArgb("#C4C4C4"),
            MaxLines = 3,
            LineBreakMode = LineBreakMode.TailTruncation
        };

        textStack.Children.Add(titleLabel);
        textStack.Children.Add(authorLabel);
        textStack.Children.Add(descLabel);
        grid.Children.Add(textStack);

        // „CHCI ČÍST.“ = žlutá výplň, černý text (barva značky)
        var likeStamp = new Border
        {
            BackgroundColor = Color.FromArgb("#40FFE95A"),
            StrokeThickness = 0,
            Opacity = 0,
            ZIndex = 10,
            InputTransparent = true,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = new CornerRadius(12) }
        };

        var likeInnerBorder = new Border
        {
            HorizontalOptions = LayoutOptions.Center,
            VerticalOptions = LayoutOptions.Center,
            BackgroundColor = Theme.Fixed("Accent"),
            Stroke = new SolidColorBrush(Theme.Fixed("Black")),
            StrokeThickness = 3,
            Rotation = -15,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = new CornerRadius(8) }
        };
        likeInnerBorder.Content = new Label
        {
            Text = AppResources.Dating_StampLike,
            FontFamily = "BricolageBold",
            FontSize = 34,
            TextColor = Theme.Fixed("OnAccent"),
            Margin = new Thickness(20, 8)
        };
        likeStamp.Content = likeInnerBorder;
        grid.Children.Add(likeStamp);

        // „ZAHODIT.“ = bílý obrys na ztmavené kartě
        var nopeStamp = new Border
        {
            BackgroundColor = Color.FromArgb("#73000000"),
            StrokeThickness = 0,
            Opacity = 0,
            ZIndex = 10,
            InputTransparent = true,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = new CornerRadius(12) }
        };

        var nopeInnerBorder = new Border
        {
            HorizontalOptions = LayoutOptions.Center,
            VerticalOptions = LayoutOptions.Center,
            BackgroundColor = Colors.Transparent,
            Stroke = new SolidColorBrush(Colors.White),
            StrokeThickness = 4,
            Rotation = 15,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = new CornerRadius(8) }
        };
        nopeInnerBorder.Content = new Label
        {
            Text = AppResources.Dating_StampNope,
            FontFamily = "BricolageBold",
            FontSize = 34,
            TextColor = Colors.White,
            Margin = new Thickness(20, 8)
        };
        nopeStamp.Content = nopeInnerBorder;
        grid.Children.Add(nopeStamp);
        border.Content = grid;
        hitTarget.Children.Add(border);

        var state = new CardSwipeState
        {
            CardVisual = border,
            LikeStamp = likeStamp,
            NopeStamp = nopeStamp,
            Book = book
        };
        hitTarget.Resources = new ResourceDictionary { { "State", state } };

        var tapGesture = new TapGestureRecognizer();
        tapGesture.Tapped += async (s, e) =>
        {
            book.StatusIndex = -1;
            await Navigation.PushAsync(new BookDetailPage(book, _apiService));
        };
        hitTarget.GestureRecognizers.Add(tapGesture);

        var panGesture = new PanGestureRecognizer();
        panGesture.PanUpdated += OnPanUpdated;
        hitTarget.GestureRecognizers.Add(panGesture);

        return hitTarget;
    }

    // ── Pan handler ───────────────────────────────────────────────────────────

    private const double StampFullOpacityAt = 60.0;
    private const double PanDeadzone = 15.0;    
    private const double SwipeThreshold = 40.0; 
    private const double MaxRotationDegrees = 20.0;
    private const double MaxDownwardDrag = 50.0; 

    private static readonly double PanScaleCorrection = ComputePanScaleCorrection();

    private static double ComputePanScaleCorrection()
    {
        if (DeviceInfo.Platform != DevicePlatform.Android)
            return 1.0;

        var density = DeviceDisplay.Current.MainDisplayInfo.Density;
        return density > 0 ? 1.0 / density : 1.0;
    }

    private void OnPanUpdated(object sender, PanUpdatedEventArgs e)
    {
        if (_isAnimatingSwipe) return;

        var hitTarget = (Grid)sender;
        if (!hitTarget.Resources.TryGetValue("State", out var stateObj) || stateObj is not CardSwipeState state)
            return;

        var card = state.CardVisual;

        switch (e.StatusType)
        {
            case GestureStatus.Started:
                state.IsPanActive = false;
                Microsoft.Maui.Controls.ViewExtensions.CancelAnimations(card);
                break;

            case GestureStatus.Running:
                double correctedX = e.TotalX * PanScaleCorrection;
                double correctedY = e.TotalY * PanScaleCorrection;

                if (!state.IsPanActive)
                {
                    if (Math.Abs(correctedX) > PanDeadzone || Math.Abs(correctedY) > PanDeadzone)
                    {
                        state.IsPanActive = true;
                    }
                    else
                    {
                        return; 
                    }
                }

                card.TranslationX = correctedX;
                card.TranslationY = Math.Clamp(correctedY, 0, MaxDownwardDrag);

                double width = CardStackGrid.Width > 0 ? CardStackGrid.Width : (this.Width > 0 ? this.Width : 400);
                double rotationProgress = Math.Clamp(correctedX / (width / 2.0), -1.0, 1.0);
                card.Rotation = rotationProgress * MaxRotationDegrees;

                double absX = Math.Abs(correctedX);
                card.Opacity = Math.Max(0.5, 1 - (absX / 500));

                double stampOpacity = Math.Clamp(absX / StampFullOpacityAt, 0, 1);

                if (state.LikeStamp != null)
                    state.LikeStamp.Opacity = correctedX > 0 ? stampOpacity : 0;

                if (state.NopeStamp != null)
                    state.NopeStamp.Opacity = correctedX < 0 ? stampOpacity : 0;
                break;

            case GestureStatus.Completed:
            case GestureStatus.Canceled:
                if (state.IsPanActive)
                {
                    if (card.TranslationX > SwipeThreshold)
                    {
                        _isAnimatingSwipe = true; 
                        SwipeCard(hitTarget, state, true);
                    }
                    else if (card.TranslationX < -SwipeThreshold)
                    {
                        _isAnimatingSwipe = true; 
                        SwipeCard(hitTarget, state, false);
                    }
                    else
                    {
                        card.TranslateTo(0, 0, 250, Easing.SpringOut);
                        card.RotateTo(0, 250, Easing.SpringOut);
                        card.FadeTo(1, 250);

                        if (state.LikeStamp != null) state.LikeStamp.Opacity = 0;
                        if (state.NopeStamp != null) state.NopeStamp.Opacity = 0;
                    }
                }
                else
                {
                    card.TranslationX = 0;
                    card.TranslationY = 0;
                    card.Rotation = 0;
                }

                state.IsPanActive = false;
                break;
        }
    }

    private bool _isRefreshing;

    private async void OnRefreshBooksClicked(object sender, EventArgs e)
    {
        if (_isRefreshing) return;
        _isRefreshing = true;
        if (sender is VisualElement btn) btn.IsEnabled = false;

        try
        {
            await LoadBooks(isRefresh: true);
        }
        finally
        {
            if (sender is VisualElement btn2) btn2.IsEnabled = true;
            _isRefreshing = false;
        }
    }

    // ── Tlačítka ✕ / ♥ (stejná logika jako swipe) ───────────────────────────

    private void OnLikeTapped(object sender, TappedEventArgs e) => SwipeTopCard(liked: true);
    private void OnNopeTapped(object sender, TappedEventArgs e) => SwipeTopCard(liked: false);

    private void SwipeTopCard(bool liked)
    {
        if (_isAnimatingSwipe) return;

        // Horní karta = první kniha dávky (po swipu mají obě karty ZIndex 0, nelze řadit podle něj)
        var topBook = _activeBooks.FirstOrDefault();
        var top = CardStackGrid.Children.OfType<Grid>().FirstOrDefault(c => ReferenceEquals(c.BindingContext, topBook));
        if (top == null || !top.Resources.TryGetValue("State", out var stateObj) || stateObj is not CardSwipeState state)
            return;

        _isAnimatingSwipe = true;
        var stamp = liked ? state.LikeStamp : state.NopeStamp;
        if (stamp != null) stamp.Opacity = 1;
        SwipeCard(top, state, liked);
    }
}