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

        try
        {
            var myBooks = await _apiService.GetTbrListAsync() ?? new List<Book>();
            var myIds = myBooks.Select(b => b.Id).ToHashSet();
            var books = await _apiService.GetDatingBooksAsync();

            if (books == null || !books.Any())
            {
                ShowEmptyState("Nelze se spojit se serverem. Zkontroluj připojení k internetu, nebo to zkus za chvíli (možná právě probíhá údržba).");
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

    private async void SwipeCard(Grid hitTarget, CardSwipeState state, bool liked)
    {
        // Okamžitě zakázat další dotyky na tuto konkrétní kartu
        hitTarget.InputTransparent = true;

        var book = state.Book;
        var card = state.CardVisual;

        SaveSwipe(book.Id);
        _activeBooks.Remove(book);

        double width = CardStackGrid.Width > 0 ? CardStackGrid.Width : (this.Width > 0 ? this.Width : 400);
        double endX = liked ? width * 1.6 : -width * 1.6;

        // Odeslání API callu na pozadí (_) bez použití 'await'. 
        // Díky tomu nečekáme na server a UI může plynule pokračovat.
        if (liked)
        {
            _ = _apiService.AddToTbrAsync(book.Id);
        }

        // Počkáme 200ms na odlet karty
        await Task.WhenAll(
            card.TranslateTo(endX, card.TranslationY, 200, Easing.Linear),
            card.FadeTo(0, 200)
        );

        CardStackGrid.Children.Remove(hitTarget);

        // Karta je pryč, ODEMKNOUT pro další swipe
        _isAnimatingSwipe = false;

        if (CardStackGrid.Children.Count == 0)
        {
            MainThread.BeginInvokeOnMainThread(() => EmptyStateView.IsVisible = true);
        }
    }

    // ── Per-card gesture state ───────────────────────────────────────────────
    // The old code kept a single `_isPanActive` bool as a field on the PAGE,
    // shared by every card's PanGestureRecognizer (they all point at the same
    // OnPanUpdated method). With 15 cards stacked and gestures firing during
    // an in-flight removal animation, that shared bit of state can get
    // stepped on by the wrong card. Each card now owns its own state object,
    // so there's no cross-talk between cards regardless of timing.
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
        // ── "Hit target" — the ONLY element carrying gesture recognizers.
        // It is NEVER given TranslationX/Y or Rotation, on purpose.
        //
        // Root cause of the reported bug: the previous version attached the
        // PanGestureRecognizer directly to the same Border it was rotating
        // and translating every frame. MAUI computes each PanUpdated delta
        // relative to the element the recognizer is attached to — once that
        // element's own transform is changing mid-gesture, the touch
        // coordinate frame is being recalculated on top of a moving
        // reference. That mismatch is exactly what produces sign flips
        // ("switching sides"), runaway deltas (the card "disappearing"),
        // and general jitter — worst on fast/vertical drags, which perturb
        // the accumulated rotation the most.
        //
        // Fix: split "what receives touch" from "what gets drawn moving".
        // This wrapper stays at identity transform for its entire life, so
        // the coordinate frame PanUpdated reports against never moves.
        var hitTarget = new Grid
        {
            BackgroundColor = Colors.Transparent,
            AutomationId = $"card_{book.Id}",
            BindingContext = book
        };

        // ── Visual card — the only element that actually moves. ─────────────
        var border = new Border
        {
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = new CornerRadius(15) },
            StrokeThickness = 0,
            BackgroundColor = Colors.Transparent,
            BindingContext = book,

            // This is your "imaginary circle" idea, done through MAUI's
            // transform pivot instead of hand-rolled trig: AnchorY > 1 moves
            // the rotation pivot below the card's own bounds (2.5 ≈ 1.5
            // card-heights beneath it). Combined with Rotation + Translation,
            // every point on the card — including its top edge — sweeps
            // along a circular arc around that pivot automatically, always
            // radial to it. Same physical result as manually placing the
            // card on a circle's circumference, computed once per frame by
            // the transform matrix instead of by accumulating trig yourself
            // (which is where a manual approach usually reintroduces drift).
            // Tune between ~1.8 (snappier) and ~3.5 (gentler) to taste.
            AnchorY = 2.5
        };

        var grid = new Grid();

        // ── Cover image ────────────────────────────────────────────────────────
        var imageSource = new UriImageSource
        {
            Uri = new Uri(book.DisplayCover),
            CachingEnabled = true,
            CacheValidity = TimeSpan.FromDays(7)
        };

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
        // Simple, direct rotation — the actual fix for clipping lives below,
        // where ClipChildren is disabled on this card's content Grid.
        // ── OVERLAY: "CHCI ČÍST" (zelený tint + středové razítko) ─────────────────
        var likeStamp = new Border
        {
            BackgroundColor = Color.FromArgb("#664CAF50"), // Jemný zelený nádech přes celou obálku
            StrokeThickness = 0,
            Opacity = 0,
            ZIndex = 10,
            InputTransparent = true,
            // Drží tvar karty, aby tint nepřetekl do rohů
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = new CornerRadius(15) }
        };

        var likeInnerBorder = new Border
        {
            HorizontalOptions = LayoutOptions.Center,
            VerticalOptions = LayoutOptions.Center,
            BackgroundColor = Colors.Transparent,
            Stroke = Color.FromArgb("#4CAF50"),
            StrokeThickness = 6,
            Rotation = -15, // Rotace je uprostřed, takže nedojde k oříznutí
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = new CornerRadius(10) }
        };
        likeInnerBorder.Content = new Label
        {
            Text = "CHCI ČÍST",
            FontFamily = "BricolageBold",
            FontSize = 38, // Zvětšeno pro větší důraz
            TextColor = Color.FromArgb("#4CAF50"),
            Margin = new Thickness(20, 10)
        };
        likeStamp.Content = likeInnerBorder;
        grid.Children.Add(likeStamp);

        // ── OVERLAY: "ZAHODIT" (červený tint + středové razítko) ───────────────────
        var nopeStamp = new Border
        {
            BackgroundColor = Color.FromArgb("#66FF6B6B"), // Jemný červený nádech
            StrokeThickness = 0,
            Opacity = 0,
            ZIndex = 10,
            InputTransparent = true,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = new CornerRadius(15) }
        };

        var nopeInnerBorder = new Border
        {
            HorizontalOptions = LayoutOptions.Center,
            VerticalOptions = LayoutOptions.Center,
            BackgroundColor = Colors.Transparent,
            Stroke = Color.FromArgb("#FF6B6B"),
            StrokeThickness = 6,
            Rotation = 15,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = new CornerRadius(10) }
        };
        nopeInnerBorder.Content = new Label
        {
            Text = "ZAHODIT",
            FontFamily = "BricolageBold",
            FontSize = 38,
            TextColor = Color.FromArgb("#FF6B6B"),
            Margin = new Thickness(20, 10)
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

        // ── Gestures — both attached to the untransformed hitTarget ──────────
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

    private const double StampFullOpacityAt = 120.0;
    private const double PanDeadzone = 15.0;    // Tolerance pohybu v pixelech
    private const double SwipeThreshold = 80.0; // Pixelů od středu pro potvrzení swipu
    private const double MaxRotationDegrees = 20.0;
    private const double MaxDownwardDrag = 50.0; // Kolik dolů se karta smí prohnout, ať nezajede pod BottomNavBar

    // On some Android hardware (seen on MIUI/Xiaomi devices, e.g. Redmi 10C),
    // PanGestureRecognizer.TotalX/TotalY come back scaled by the screen's
    // pixel density instead of already being in device-independent units —
    // the drag visually outruns the finger by roughly that device's density
    // factor. This computes a one-time correction from the device's actual
    // reported density and is a no-op (1.0) everywhere else, including iOS,
    // which reports translation in points natively.
    // If it still doesn't match your finger 1:1 after testing, multiply this
    // by a manual fudge factor here rather than touching the logic below.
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
        // ZÁMEK: Pokud karta odlétá, kompletně ignorujeme dotyky
        if (_isAnimatingSwipe) return;

        var hitTarget = (Grid)sender;
        if (!hitTarget.Resources.TryGetValue("State", out var stateObj) || stateObj is not CardSwipeState state)
            return;

        var card = state.CardVisual;

        switch (e.StatusType)
        {
            case GestureStatus.Started:
                state.IsPanActive = false;
                // Kill any snap-back/swipe-out animation still running on
                // THIS card from a previous gesture, so it can't fight the
                // direct TranslationX/Y assignments a new drag is about to
                // make. This alone accounts for a chunk of the "wobbling" —
                // a still-easing TranslateTo/RotateTo racing against a fresh
                // finger-driven value every frame.
                Microsoft.Maui.Controls.ViewExtensions.CancelAnimations(card);
                break;

            case GestureStatus.Running:
                // Correct for the device-density mismatch described above
                // before anything else touches these numbers — deadzone,
                // translation, and rotation all key off the corrected value.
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
                        return; // Ignorujeme mikropohyby
                    }
                }

                card.TranslationX = correctedX;

                // Only allow the card to sag downward a little, never lift
                // upward, and never sag far enough to reach the bottom nav.
                card.TranslationY = Math.Clamp(correctedY, 0, MaxDownwardDrag);

                // Rotation scaled to a FRACTION of the card's own width rather
                // than raw pixels, so the tilt feels the same on a phone and
                // a tablet. Full tilt (MaxRotationDegrees) is reached at
                // roughly half the card width dragged, then clamped — no more
                // unbounded 60°+ spins on a fast swipe like before.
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
                        _isAnimatingSwipe = true; // ZAMKNOUT
                        SwipeCard(hitTarget, state, true);
                    }
                    else if (card.TranslationX < -SwipeThreshold)
                    {
                        _isAnimatingSwipe = true; // ZAMKNOUT
                        SwipeCard(hitTarget, state, false);
                    }
                    else
                    {
                        // Snap back s plynulou animací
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

    // ── Refresh button ────────────────────────────────────────────────────────

    private async void OnRefreshBooksClicked(object sender, EventArgs e)
    {
        if (sender is ImageButton btn) btn.IsEnabled = false;

        await LoadBooks(isRefresh: true);

        if (sender is ImageButton btn2) btn2.IsEnabled = true;
    }
}