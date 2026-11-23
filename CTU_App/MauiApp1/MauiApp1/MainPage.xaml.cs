using Microsoft.Maui.Controls.Shapes;
using Plugin.LocalNotification;
using Plugin.LocalNotification.AndroidOption;
using System.Text.Json;
using CtuApp.Services;
using CtuApp.Controls;
using Sentry;
namespace CtuApp;

public partial class MainPage : TabRootPage
{
    int dayStreak = 0;
    DateTime lastReadingDay;
    int CalendarYear = DateTime.Today.Year;
    int CalendarMonth = DateTime.Today.Month;
    readonly string[] monthNames = ["Leden", "Únor", "Březen", "Duben", "Květen", "Červen", "Červenec", "Srpen", "Září", "Říjen", "Listopad", "Prosinec"];
    readonly List<DateTime> readDays = [];
    readonly List<DateTime> freezedDays = [];
    double fireProgress = 0;
    int StreakFrezes = 1;
    readonly List<Border> _calendarCells = [];
    readonly BookApiService _bookApiService;
    readonly DeviceRegistrationService _deviceRegistrationService;
    private readonly IDispatcherTimer _fireTimer;

    public MainPage(BookApiService bookApiService, DeviceRegistrationService deviceRegistrationService)
    {
        InitializeComponent();
        _bookApiService = bookApiService;
        _deviceRegistrationService = deviceRegistrationService;

        // 1. STATICKÉ UI (Hrubá stavba)
        string[] dayNames = ["Po", "Út", "St", "Čt", "Pá", "So", "Ne"];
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


        // 2. PŘÍPRAVA NA POZADÍ
        var timer = Application.Current.Dispatcher.CreateTimer();
        timer.Interval = TimeSpan.FromSeconds(30);
        timer.Tick += (s, e) => UpdateFireProgress();
        timer.Start();

        _fireTimer = Application.Current.Dispatcher.CreateTimer();
        _fireTimer.Interval = TimeSpan.FromSeconds(30);
        _fireTimer.Tick += (s, e) => UpdateFireProgress();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        _fireTimer.Start();
        Application.Current!.RequestedThemeChanged += OnThemeChanged;

        // Safety net for the very first launch: if consent was granted mid-session,
        // App.OnStart already returned early (AgreedToLegal wasn't set yet at that
        // point) and FCM device registration never ran that session. This call is
        // idempotent and cheap once already done — it's a no-op in every other case.
        _ = _deviceRegistrationService.EnsureRegisteredAsync();

        if (await LocalNotificationCenter.Current.AreNotificationsEnabled() == false)
        {
            await LocalNotificationCenter.Current.RequestNotificationPermission();
        }
        if (Connectivity.Current.NetworkAccess != NetworkAccess.Internet)
        {
            await DisplayAlert("Bez připojení", "Aplikace vyžaduje připojení k internetu. Bez sítě teď nebude fungovat.", "Rozumím");
            return; // Zastaví provádění dalšího kódu v OnAppearing, aby to nespadlo na síťových dotazech
        }
        // 0. SYNC SE SERVEREM (Aktualizuje data přímo z PostgreSQL a uloží je do Preferences)
        await _bookApiService.PullUserStreakAsync();

        // 1. NAČTENÍ TVRDÝCH DAT Z DATABÁZE
        lastReadingDay = Preferences.Get("lastReadingDay", DateTime.Today.AddDays(-1));
        dayStreak = Preferences.Get("dayStreak", 0);
        StreakFrezes = Preferences.Default.Get("StreakFreezes", 1);
        string savedReadDays = Preferences.Get("readDays", "[]");
        string savedFreezedDays = Preferences.Get("freezedDays", "[]");

        var deserializedReadDays = JsonSerializer.Deserialize<List<DateTime>>(savedReadDays);
        var deserializedFreezedDays = JsonSerializer.Deserialize<List<DateTime>>(savedFreezedDays);
        if (deserializedReadDays != null)
        {
            readDays.Clear();
            readDays.AddRange(deserializedReadDays);
            freezedDays.Clear();
            freezedDays.AddRange(deserializedFreezedDays);
        }

        // 2. OPRAVA UI
        UpdateStreakUI();

        // 3. LOGIKA PRO TLAČÍTKO - Zámek
        if (lastReadingDay.Date == DateTime.Today)
        {
            ReadButton.Text = "Přečteno!";
            ReadButton.IsEnabled = false;
        }
        else
        {
            ReadButton.Text = "Čtu";
            ReadButton.IsEnabled = true;
        }
        CalendarMonth = DateTime.Today.Month;
        CalendarYear = DateTime.Today.Year;
        Month_Year.Text = $"{monthNames[CalendarMonth - 1]} {CalendarYear}";
        ScheduleDailyReminder();
        Dispatcher.Dispatch(() =>
        {
            UpdateFireProgress();
            DrawCalendar(CalendarYear, CalendarMonth);
        });
        bool hasSeenTutorial = Preferences.Get("HasSeenMainTutorial", false);
        TutorialOverlay.IsVisible = !hasSeenTutorial;
    }
    private void OnTutorialDismissed(object sender, EventArgs e)
    {
        Preferences.Set("HasSeenMainTutorial", true);
        TutorialOverlay.IsVisible = false;
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        _fireTimer.Stop();
        Application.Current!.RequestedThemeChanged -= OnThemeChanged;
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
        FreezeCaption.Text = StreakFrezes == 1 ? "kapka" : StreakFrezes is >= 2 and <= 4 ? "kapky" : "kapek";

        DayStreakText.Text = dayStreak.ToString();
        StreakCaption.Text = dayStreak == 1 ? "den v řadě" : dayStreak is >= 2 and <= 4 ? "dny v řadě" : "dní v řadě";
        SemanticProperties.SetDescription(DayStreakLabel, $"{dayStreak} {StreakCaption.Text}");

        // Milník: od 10 dní se kniha „otevře“ (dřív obrázek zavřené/otevřené knihy)
        BookIcon.Data = (Geometry)Application.Current!.Resources[dayStreak >= 10 ? "IcBookOpen" : "IcBookClosed"];
    }

    private void UpdateFireProgress()
    {
        if (lastReadingDay.Date == DateTime.Today)
        {
            FuseView.IsSafe = true;
            FuseCaption.Text = "Dnes máš přečteno. Oheň je v bezpečí.";
            return;
        }

        FuseView.IsSafe = false;

        // 1. Časový progres (0.0 až 1.0)
        double totalSecondsInDay = 86400.0;
        fireProgress = DateTime.Now.TimeOfDay.TotalSeconds / totalSecondsInDay;
        fireProgress = Math.Clamp(fireProgress, 0, 1);

        // 2. Pozici a velikost ohně kreslí FuseView podle progresu
        FuseView.Progress = fireProgress;
        FuseCaption.Text = "Oheň dohoří o půlnoci. Přečti si dnes aspoň kousek.";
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
                Title = "Cítíš ten kouř?",
                Description = "Plameny se blíží! Přečti si aspoň kousek, ať tvé úsilí nelehne popelem.",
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
                    Title = "Kritický stav!",
                    Description = "Nemáš žádné kapky vody. Pokud dnes nic nepřečteš, tvůj streak nenávratně končí.",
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
        ReadButton.Text = "Odesílám...";

        // Paměť pro vizuál kalendáře (abychom dokázali obarvit modré čtverečky zameškaných dnů)
        DateTime oldLastReadDay = lastReadingDay.Date;
        int oldFreezes = StreakFrezes;

        // 1. NEPRŮSTŘELNÁ LOGIKA Z BACKENDU
        var result = await _bookApiService.MarkReadTodayAsync();

        if (result == null)
        {
            // Fallback při výpadku sítě - nic se neuloží a uživatel může zkusit znovu
            ReadButton.IsEnabled = true;
            ReadButton.Text = "Čtu";
            await DisplayAlert("Chyba sítě", "Nepodařilo se spojit se serverem. Zkontroluj připojení a zkus to znovu.", "OK");
            return;
        }

        // 2. APLIKACE TVRDÝCH DAT ZE SERVERU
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

        ReadButton.Text = "Přečteno!";

        ScheduleDailyReminder();

        DrawCalendar(DateTime.Today.Year, DateTime.Today.Month);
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
                $"{dateIterator:d. M.}{(hasRead ? ", přečteno" : hasFreezed ? ", zachráněno kapkou" : "")}{(isToday ? ", dnes" : "")}");

            dateIterator = dateIterator.AddDays(1);
        }
    }
}