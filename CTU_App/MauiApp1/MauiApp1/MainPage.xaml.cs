using Microsoft.Maui.Controls.Shapes;
using Plugin.LocalNotification;
using Plugin.LocalNotification.AndroidOption;
using System.Text.Json;
using CtuApp.Services;
using CtuApp.Controls;
using Sentry;
using CtuApp.Resources.Strings;
namespace CtuApp;

public partial class MainPage : TabRootPage
{
    int dayStreak = 0;
    DateTime lastReadingDay;
    int CalendarYear = DateTime.Today.Year;
    int CalendarMonth = DateTime.Today.Month;
    readonly string[] monthNames = AppResources.Diary_MonthNames.Split(';');
    readonly List<DateTime> readDays = [];
    readonly List<DateTime> freezedDays = [];
    double fireProgress = 0;
    int StreakFrezes = 1;
    readonly List<Border> _calendarCells = [];
    readonly BookApiService _bookApiService;
    readonly DeviceRegistrationService _deviceRegistrationService;
    readonly DataCache _dataCache;
    private readonly IDispatcherTimer _fireTimer;

    // Krátký timeout synchronizace streaku: kalendář už je vykreslený z lokálních dat,
    // při pomalém/nedostupném serveru se na pozadí tiše vzdáme a zůstaneme u nich.
    private static readonly TimeSpan StreakSyncTimeout = TimeSpan.FromSeconds(3.5);
    private Task? _streakSyncTask;

    /// <summary>Preferences: čas poslední úspěšné synchronizace streaku (UTC) – pro e-mail podpory.</summary>
    public const string LastStreakSyncKey = "LastStreakSyncUtc";

    // Nabídka večerní připomínky (bug list bod 17): 0 = nenabídnuto, 1 = jednou „Teď ne“, 2 = vyřízeno
    private const string ReminderPromptStateKey = "ReminderPromptState";
    private static bool _reminderOfferedThisRun;

    public MainPage(BookApiService bookApiService, DeviceRegistrationService deviceRegistrationService, DataCache dataCache)
    {
        InitializeComponent();
        _bookApiService = bookApiService;
        _deviceRegistrationService = deviceRegistrationService;
        _dataCache = dataCache;

        // 1. STATICKÉ UI (Hrubá stavba)
        string[] dayNames = AppResources.Diary_DayNames.Split(';');
        for (int c = 0; c < 7; c++)
        {
            var dayLabel = new Label
            {
                Text = dayNames[c],
                FontFamily = "BricolageBold",
                FontSize = 12,
                CharacterSpacing = 1.5,
                HorizontalOptions = LayoutOptions.Center,
                VerticalOptions = LayoutOptions.Center,
            };
            Theme.Set(dayLabel, Label.TextColorProperty, "InkMuted");
            DaysGrid.Add(dayLabel, c, 0);
        }
        for (int i = 0; i < 42; i++)
        {
            var border = new Border
            {
                HeightRequest = 40,
                StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 8 },
                Content = new Grid
                {
                    Children =
                    {
                        new Label
                        {
                            HorizontalOptions = LayoutOptions.Center,
                            VerticalOptions = LayoutOptions.Center,
                            FontFamily = "BricolageBold",
                            FontSize = 15,
                        },
                        new Microsoft.Maui.Controls.Shapes.Path
                        {
                            Data = (Geometry)Application.Current!.Resources["IcDrop"],
                            Style = (Style)Application.Current.Resources["Icon"],
                            StrokeThickness = 1.5,
                            Aspect = Stretch.Uniform,
                            WidthRequest = 9,
                            HeightRequest = 11,
                            HorizontalOptions = LayoutOptions.End,
                            VerticalOptions = LayoutOptions.End,
                            Margin = new Thickness(0, 0, 3, 3),
                            IsVisible = false,
                        },
                    },
                },
            };
            _calendarCells.Add(border);
            CalendarGrid.Add(border, i % 7, i / 7);
        }


        // 2. PŘÍPRAVA NA POZADÍ (doutnák se posouvá jen když je Deník vidět: start/stop v OnAppearing/OnDisappearing)
        _fireTimer = Application.Current.Dispatcher.CreateTimer();
        _fireTimer.Interval = TimeSpan.FromSeconds(30);
        _fireTimer.Tick += (s, e) => UpdateFireProgress();
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();

        // 1. Tutoriál hned – je to jen čtení Preferences, na síti nezávisí
        TutorialOverlay.IsVisible = !Preferences.Get("HasSeenMainTutorial", false);

        _fireTimer.Start();
        Application.Current!.RequestedThemeChanged += OnThemeChanged;
        _dataCache.StreakSyncRequested += OnStreakSyncRequested;

        // 2. Okamžité vykreslení z lokálních dat (Preferences) – bez čekání na síť či dialogy
        CalendarMonth = DateTime.Today.Month;
        CalendarYear = DateTime.Today.Year;
        LoadLocalStreakData();
        RenderStreak();

        // 3. Až po vykreslení: registrace zařízení, synchronizace streaku, oprávnění k notifikacím
        _ = AfterFirstRenderAsync();
    }

    private async Task AfterFirstRenderAsync()
    {
        try
        {
            // Pojistka pro úplně první spuštění (souhlas udělený během běhu) – idempotentní, levné
            _ = _deviceRegistrationService.EnsureRegisteredAsync();

            ScheduleDailyReminder();

            if (_dataCache.ShouldSyncStreak)
                await SyncStreakAsync();

            // Stávající uživatelé (tutoriál už viděli) dostanou nabídku jednou po aktualizaci;
            // noví až po zavření tutoriálu (OnTutorialDismissed), ne naráz s ním
            if (!TutorialOverlay.IsVisible && Preferences.Get(ReminderPromptStateKey, 0) == 0)
                await OfferRemindersAsync();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[DENÍK] Chyba po vykreslení: {ex.Message}");
        }
    }

    // Synchronizace se serverem na pozadí; UI se po úspěchu jen překreslí z nových Preferences
    private Task SyncStreakAsync()
    {
        if (_streakSyncTask is { IsCompleted: false }) return _streakSyncTask;
        if (Connectivity.Current.NetworkAccess != NetworkAccess.Internet) return Task.CompletedTask;
        return _streakSyncTask = SyncStreakCoreAsync();
    }

    private async Task SyncStreakCoreAsync()
    {
        bool ok = false;
        try
        {
            using var cts = new CancellationTokenSource(StreakSyncTimeout);
            ok = await _bookApiService.PullUserStreakAsync(cts.Token);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[DENÍK] Synchronizace streaku selhala: {ex.Message}");
        }
        _dataCache.MarkStreakSyncAttempt(ok);
        if (!ok) return;
        Preferences.Set(LastStreakSyncKey, DateTime.UtcNow);

        MainThread.BeginInvokeOnMainThread(() =>
        {
            LoadLocalStreakData();
            RenderStreak();
            ScheduleDailyReminder();
        });
    }

    // Návrat z pozadí (App.OnResume): mohl se změnit den i stav na serveru
    private void OnStreakSyncRequested(object? sender, EventArgs e) => MainThread.BeginInvokeOnMainThread(() =>
    {
        LoadLocalStreakData();
        RenderStreak();
        _ = SyncStreakAsync();
    });

    private void LoadLocalStreakData()
    {
        lastReadingDay = Preferences.Get("lastReadingDay", DateTime.Today.AddDays(-1));
        dayStreak = Preferences.Get("dayStreak", 0);
        StreakFrezes = Preferences.Default.Get("StreakFreezes", 1);

        try
        {
            var deserializedReadDays = JsonSerializer.Deserialize<List<DateTime>>(Preferences.Get("readDays", "[]"));
            var deserializedFreezedDays = JsonSerializer.Deserialize<List<DateTime>>(Preferences.Get("freezedDays", "[]"));
            readDays.Clear();
            if (deserializedReadDays != null) readDays.AddRange(deserializedReadDays);
            freezedDays.Clear();
            if (deserializedFreezedDays != null) freezedDays.AddRange(deserializedFreezedDays);
        }
        catch (JsonException ex)
        {
            System.Diagnostics.Debug.WriteLine($"[DENÍK] Poškozená lokální data kalendáře: {ex.Message}");
        }
    }

    // Streak, tlačítko, kalendář a doutnák z načtených hodnot
    private void RenderStreak()
    {
        UpdateStreakUI();

        if (lastReadingDay.Date == DateTime.Today)
        {
            ReadButton.Text = AppResources.Diary_ReadDone;
            ReadButton.IsEnabled = false;
        }
        else
        {
            ReadButton.Text = AppResources.Diary_ReadButton;
            ReadButton.IsEnabled = true;
        }
        Month_Year.Text = $"{monthNames[CalendarMonth - 1]} {CalendarYear}";
        UpdateFireProgress();
        DrawCalendar(CalendarYear, CalendarMonth);
    }

    private async void OnTutorialDismissed(object sender, EventArgs e)
    {
        Preferences.Set("HasSeenMainTutorial", true);
        TutorialOverlay.IsVisible = false;
        await OfferRemindersAsync();
    }

    /// <summary>
    /// Vlastní nabídka večerní připomínky před systémovým dialogem: nejdřív vysvětlit k čemu, systémový dotaz
    /// až po „Ano“. „Teď ne“ se nabídne ještě jednou po prvním přečteném dni, pak už ne.
    /// </summary>
    private async Task OfferRemindersAsync()
    {
        try
        {
            int state = Preferences.Get(ReminderPromptStateKey, 0);
            if (state >= 2 || _reminderOfferedThisRun || TutorialOverlay.IsVisible) return;

            // Oznámení už povolená (nebo Android < 13, kde se nepovolují zvlášť) → není co nabízet
            if (await LocalNotificationCenter.Current.AreNotificationsEnabled())
            {
                Preferences.Set(ReminderPromptStateKey, 2);
                return;
            }

            _reminderOfferedThisRun = true;
            bool accept = await DisplayAlert(AppResources.Diary_ReminderOfferTitle, AppResources.Diary_ReminderOfferText,
                AppResources.Diary_ReminderOfferYes, AppResources.Diary_ReminderOfferNo);

            if (accept)
            {
                Preferences.Set(ReminderPromptStateKey, 2);
                await LocalNotificationCenter.Current.RequestNotificationPermission();
                ScheduleDailyReminder();
            }
            else
            {
                Preferences.Set(ReminderPromptStateKey, state + 1);
            }
        }
        catch (Exception ex)
        {
            CrashLog.Write("MainPage.OfferReminders", ex);
        }
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        _fireTimer.Stop();
        Application.Current!.RequestedThemeChanged -= OnThemeChanged;
        _dataCache.StreakSyncRequested -= OnStreakSyncRequested;
    }

    // Překreslení kalendáře a doutnáku při změně motivu (Auto/Světlý/Tmavý)
    private void OnThemeChanged(object? sender, AppThemeChangedEventArgs e) => Dispatcher.Dispatch(() =>
    {
        DrawCalendar(CalendarYear, CalendarMonth);
        UpdateFireProgress();
    });

    private void UpdateStreakUI()
    {
        StreakFreezeText.Text = StreakFrezes.ToString();
        FreezeCaption.Text = StreakFrezes == 1 ? AppResources.Diary_DropOne : StreakFrezes is >= 2 and <= 4 ? AppResources.Diary_DropFew : AppResources.Diary_DropMany;

        DayStreakText.Text = dayStreak.ToString();
        StreakCaption.Text = dayStreak == 1 ? AppResources.Diary_StreakOne : dayStreak is >= 2 and <= 4 ? AppResources.Diary_StreakFew : AppResources.Diary_StreakMany;
        SemanticProperties.SetDescription(DayStreakLabel, $"{dayStreak} {StreakCaption.Text}");

        // Milník: od 10 dní se kniha „otevře“ (dřív obrázek zavřené/otevřené knihy)
        BookIcon.Data = (Geometry)Application.Current!.Resources[dayStreak >= 10 ? "IcBookOpen" : "IcBookClosed"];
    }

    private void UpdateFireProgress()
    {
        if (lastReadingDay.Date == DateTime.Today)
        {
            FuseView.IsSafe = true;
            FuseCaption.Text = AppResources.Diary_FuseSafe;
            return;
        }

        FuseView.IsSafe = false;

        // 1. Časový progres (0.0 až 1.0)
        double totalSecondsInDay = 86400.0;
        fireProgress = DateTime.Now.TimeOfDay.TotalSeconds / totalSecondsInDay;
        fireProgress = Math.Clamp(fireProgress, 0, 1);

        // 2. Pozici a velikost ohně kreslí FuseView podle progresu
        FuseView.Progress = fireProgress;
        FuseCaption.Text = AppResources.Diary_FuseBurning;
    }

    private const int LegacyFreezeNotifBase = 1010;
    private const int LegacyFreezeNotifMaxCount = 30;

    private void CancelLegacyFreezeNotifications()
    {
        var ids = Enumerable.Range(LegacyFreezeNotifBase, LegacyFreezeNotifMaxCount).ToArray();
        LocalNotificationCenter.Current.Cancel(ids);
        LocalNotificationCenter.Current.Cancel(101);
    }

    private void ScheduleDailyReminder()
    {
        CancelLegacyFreezeNotifications();
        if (dayStreak != 0)
        {
            DateTime baseDate = (lastReadingDay.Date == DateTime.Today) ? DateTime.Today.AddDays(1) : DateTime.Today;

            var notifyTime100 = baseDate.AddHours(19);
            if (notifyTime100 < DateTime.Now) notifyTime100 = notifyTime100.AddDays(1);

            var request100 = new NotificationRequest
            {
                NotificationId = 100,
                Title = AppResources.Diary_ReminderTitle,
                Description = AppResources.Diary_ReminderText,
                Android = new AndroidOptions { IconSmallName = new AndroidIcon("notif_small_icon") },
                Schedule = new NotificationRequestSchedule
                {
                    NotifyTime = notifyTime100
                }
            };
            LocalNotificationCenter.Current.Cancel(100);
            LocalNotificationCenter.Current.Show(request100);

            if (StreakFrezes <= 0)
            {
                // Tady také použijeme baseDate
                var notifyTime101 = baseDate.AddHours(20).AddMinutes(30);
                if (notifyTime101 < DateTime.Now) notifyTime101 = notifyTime101.AddDays(1);

                var request101 = new NotificationRequest
                {
                    NotificationId = 101,
                    Title = AppResources.Diary_CriticalTitle,
                    Description = AppResources.Diary_CriticalText,
                    Android = new AndroidOptions { IconSmallName = new AndroidIcon("notif_small_icon") },
                    Schedule = new NotificationRequestSchedule
                    {
                        NotifyTime = notifyTime101
                    }
                };
                LocalNotificationCenter.Current.Cancel(101);
                LocalNotificationCenter.Current.Show(request101);
            }
        }
    }

    private async void OnReadButtonClicked(object sender, EventArgs e)
    {
        if (lastReadingDay.Date == DateTime.Today) return;

        // Ochrana před dvojklikem a zpětná vazba
        ReadButton.IsEnabled = false;
        ReadButton.Text = AppResources.Diary_Sending;

        // Rozběhnutá synchronizace by mohla po zápisu přepsat Preferences starším stavem – počkat na ni
        if (_streakSyncTask is { IsCompleted: false })
        {
            try { await _streakSyncTask; } catch { /* chyba synchronizace nevadí, server rozhodne níže */ }
        }

        // Paměť pro vizuál kalendáře (abychom dokázali obarvit modré čtverečky zameškaných dnů)
        DateTime oldLastReadDay = lastReadingDay.Date;
        int oldFreezes = StreakFrezes;

        // 1. NEPRŮSTŘELNÁ LOGIKA Z BACKENDU
        var result = await _bookApiService.MarkReadTodayAsync();

        if (result == null)
        {
            // Fallback při výpadku sítě - nic se neuloží a uživatel může zkusit znovu
            ReadButton.IsEnabled = true;
            ReadButton.Text = AppResources.Diary_ReadButton;
            await DisplayAlert(AppResources.Diary_NetworkErrorTitle, AppResources.Diary_NetworkErrorText, AppResources.Common_Ok);
            return;
        }

        // 2. APLIKACE TVRDÝCH DAT ZE SERVERU (aktuální stav – další synchronizace teď není potřeba)
        _dataCache.MarkStreakSyncAttempt(success: true);
        Preferences.Set(LastStreakSyncKey, DateTime.UtcNow);
        dayStreak = result.CurrentStreak;
        StreakFrezes = result.CurrentFreezes;
        lastReadingDay = result.LastReadDay.ToLocalTime();

        // 3. VIZUÁL KALENDÁŘE (Zápis modrých mrazíků)
        int missedDays = (DateTime.Today - oldLastReadDay).Days - 1;
        if (missedDays > 0 && oldFreezes >= missedDays)
        {
            // Pokud měl uživatel dostatek mrazíků k záchraně, obarvíme vynechané dny
            for (int i = 1; i <= missedDays; i++)
            {
                DateTime missedDate = oldLastReadDay.AddDays(i);
                if (!freezedDays.Contains(missedDate))
                    freezedDays.Add(missedDate);
            }
        }

        if (!readDays.Contains(DateTime.Today))
            readDays.Add(DateTime.Today);

        Preferences.Set("readDays", JsonSerializer.Serialize(readDays));
        Preferences.Set("freezedDays", JsonSerializer.Serialize(freezedDays));

        // 4. FINÁLNÍ ÚPRAVA UI
        UpdateStreakUI();

        ReadButton.Text = AppResources.Diary_ReadDone;

        ScheduleDailyReminder();

        // Kdo poprvé řekl „Teď ne“, dostane nabídku připomínky ještě jednou – po prvním přečteném dni
        if (Preferences.Get(ReminderPromptStateKey, 0) == 1)
            _ = OfferRemindersAsync();

        CalendarMonth = DateTime.Today.Month;
        CalendarYear = DateTime.Today.Year;
        Month_Year.Text = $"{monthNames[CalendarMonth - 1]} {CalendarYear}";
        DrawCalendar(CalendarYear, CalendarMonth);
        UpdateFireProgress();
    }

    private void OnPreviousMonth(object sender, EventArgs e)
    {
        if (CalendarMonth == 1) { CalendarMonth = 12; CalendarYear--; }
        else CalendarMonth--;
        Month_Year.Text = $"{monthNames[CalendarMonth - 1]} {CalendarYear}";
        DrawCalendar(CalendarYear, CalendarMonth);
    }

    private void OnNextMonth(object sender, EventArgs e)
    {
        if (CalendarMonth == 12) { CalendarMonth = 1; CalendarYear++; }
        else CalendarMonth++;
        Month_Year.Text = $"{monthNames[CalendarMonth - 1]} {CalendarYear}";
        DrawCalendar(CalendarYear, CalendarMonth);
    }

    private void DrawCalendar(int year, int month)
    {
        DateTime firstDayOfMonth = new(year, month, 1);
        int daysInMonth = DateTime.DaysInMonth(year, month);
        int offset = ((int)firstDayOfMonth.DayOfWeek + 6) % 7;
        DateTime dateIterator = firstDayOfMonth.AddDays(-offset);

        int totalNeededCells = offset + daysInMonth;
        bool needsSixthRow = totalNeededCells > 35;

        Color ink = Theme.Get("Ink"), inkMuted = Theme.Get("InkMuted");
        Color accent = Theme.Fixed("Accent"), onAccent = Theme.Fixed("OnAccent"), accentEdge = Theme.Get("AccentEdge");

        for (int i = 0; i < 42; i++)
        {
            var border = _calendarCells[i];
            var cell = (Grid)border.Content;
            var label = (Label)cell.Children[0];
            var drop = (Microsoft.Maui.Controls.Shapes.Path)cell.Children[1];
            bool isCurrentMonth = dateIterator.Month == month;
            bool hasRead = readDays.Contains(dateIterator.Date);
            bool hasFreezed = freezedDays.Contains(dateIterator.Date);

            if (i >= 35 && !needsSixthRow)
            {
                border.IsVisible = false;
                dateIterator = dateIterator.AddDays(1);
                continue;
            }
            border.IsVisible = true;

            label.Text = dateIterator.Day.ToString();
            bool isToday = dateIterator.Date == DateTime.Today;

            // Výchozí: bez výplně; jiné měsíce tlumeně
            border.Background = new SolidColorBrush(Colors.Transparent);
            border.Stroke = new SolidColorBrush(Colors.Transparent);
            border.StrokeThickness = 0;
            border.StrokeDashArray = null;
            border.Opacity = isCurrentMonth ? 1.0 : 0.45;
            label.TextColor = isCurrentMonth ? ink : inkMuted;
            drop.IsVisible = false;

            if (hasRead)
            {
                // přečteno = žlutá výplň, černé číslo (ve světlém motivu s linkou)
                border.Background = new SolidColorBrush(accent);
                border.Stroke = new SolidColorBrush(accentEdge);
                border.StrokeThickness = Theme.IsDark ? 0 : 1;
                label.TextColor = onAccent;
            }
            else if (hasFreezed)
            {
                // zachráněno kapkou = čárkovaný obrys a malá kapka
                border.Stroke = new SolidColorBrush(inkMuted);
                border.StrokeThickness = 1.5;
                border.StrokeDashArray = [2, 2];
                drop.IsVisible = true;
                drop.Stroke = new SolidColorBrush(ink);
            }
            else if (isCurrentMonth && dateIterator.Date > DateTime.Today)
            {
                // budoucí dny tlumeně, bez rámečku
                label.TextColor = inkMuted;
            }

            if (isToday)
            {
                border.Stroke = new SolidColorBrush(hasRead ? accentEdge : ink);
                border.StrokeThickness = 2;
                border.StrokeDashArray = null;
            }
            SemanticProperties.SetDescription(border,
                $"{dateIterator:d. M.}{(hasRead ? ", " + AppResources.Diary_LegendRead : hasFreezed ? ", " + AppResources.Diary_LegendSaved : "")}{(isToday ? ", " + AppResources.Diary_LegendToday : "")}");

            dateIterator = dateIterator.AddDays(1);
        }
    }
}