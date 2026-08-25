using Plugin.LocalNotification;
using Plugin.LocalNotification.AndroidOption;
using System.Text.Json;
using CtuApp.Services;
using Sentry;
namespace CtuApp;

public partial class MainPage : ContentPage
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
        bool isDark = Application.Current.RequestedTheme == AppTheme.Dark;
        for (int c = 0; c < 7; c++)
        {
            DaysGrid.Add(new Label
            {
                Text = dayNames[c],
                FontSize = 14,
                HorizontalOptions = LayoutOptions.Center,
                VerticalOptions = LayoutOptions.Center,
                TextColor = isDark ? Color.FromArgb("#A9A9A9") : Colors.Black,
                FontAttributes = FontAttributes.Bold
            }, c, 0);
        }
        for (int i = 0; i < 42; i++)
        {
            var border = new Border
            {
                WidthRequest = 40,
                HeightRequest = 40,
                StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 10 },
                Content = new Label
                {
                    HorizontalOptions = LayoutOptions.Center,
                    VerticalOptions = LayoutOptions.Center,
                    FontFamily = "Merriweather"
                }
            };
            _calendarCells.Add(border);
            CalendarGrid.Add(border, i % 7, i / 7);
        }

        // 2. PŘÍPRAVA NA POZADÍ
        FireContainer.SizeChanged += (s, e) => UpdateFireProgress();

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
            ReadButton.Opacity = 0.6;
            FireImage.IsVisible = false;
        }
        else
        {
            ReadButton.Text = "Čtu";
            ReadButton.IsEnabled = true;
            ReadButton.Opacity = 1.0;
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
    }

    private void UpdateStreakUI()
    {
        StreakFreezeText.Text = StreakFrezes.ToString();

        if (dayStreak <= 9)
        {
            BookImage.Source = "closed_book.png";
            BookImage.ScaleX = -1;
            DayStreakTextSingle.IsVisible = true;
            DayStreakDoubleContainer.IsVisible = false;
            DayStreakTextSingle.Text = dayStreak.ToString();
        }
        else if (dayStreak >= 10)
        {
            BookImage.Source = "opened_book.png";
            BookImage.ScaleX = 1;
            DayStreakTextSingle.IsVisible = false;
            DayStreakDoubleContainer.IsVisible = true;
            DayStreakTens.Text = (dayStreak / 10).ToString();
            DayStreakOnes.Text = (dayStreak % 10).ToString();
        }
    }

    private void UpdateFireProgress()
    {
        if (lastReadingDay.Date == DateTime.Today)
        {
            FireImage.IsVisible = false;
            FireLine.IsVisible = false;
            return;
        }

        FireImage.IsVisible = true;
        FireLine.IsVisible = true;

        // 1. Časový progres (0.0 až 1.0)
        double totalSecondsInDay = 86400.0;
        fireProgress = DateTime.Now.TimeOfDay.TotalSeconds / totalSecondsInDay;
        fireProgress = Math.Clamp(fireProgress, 0, 1);

        // 2. Pozice ohně
        double newFireImageX = 0.9 - (0.8 * fireProgress);

        // 3. PIXELOVÁ MATEMATIKA
        double w = FireContainer.Width;
        if (w <= 0) return;

        double bookContainerX = (w - 130) * 0.1;
        double lineStartX = bookContainerX + 105;
        double fireCenter = ((w - 60) * newFireImageX) + 30;

        double lineLength = fireCenter - lineStartX - 25;
        if (lineLength < 0) lineLength = 0;

        // 4. Update vizuálu
        FireImage.Scale = 1 + (fireProgress * 0.9);
        AbsoluteLayout.SetLayoutBounds(FireImage, new Rect(newFireImageX, 0.55, 60, 60));
        AbsoluteLayout.SetLayoutBounds(FireLine, new Rect(lineStartX, 93, lineLength, 3));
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
        ReadButton.Opacity = 0.6;
        FireImage.IsVisible = false;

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

        bool isDark = Application.Current.RequestedTheme == AppTheme.Dark;

        int totalNeededCells = offset + daysInMonth;
        bool needsSixthRow = totalNeededCells > 35;

        for (int i = 0; i < 42; i++)
        {
            var border = _calendarCells[i];
            var label = (Label)border.Content;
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
            label.TextColor = isDark ? Color.FromArgb("#A9A9A9") : Colors.Black;
            label.FontAttributes = isCurrentMonth ? FontAttributes.Bold : FontAttributes.None;

            border.Opacity = isCurrentMonth ? 1.0 : 0.5;

            bool isToday = dateIterator.Date == DateTime.Today;
            border.Stroke = isToday
                ? (isDark ? Color.FromArgb("#FFFFFF") : Color.FromArgb("#DAC1FF"))
                : Colors.Transparent;
            border.StrokeThickness = isToday ? 2 : 0;

            if (hasRead)
            {
                border.Background = new SolidColorBrush(
                    isDark ? Color.FromArgb("#1D711C") : Color.FromArgb("#38D435"));
            }
            else if (hasFreezed)
            {
                border.Background = new SolidColorBrush(
                    isDark ? Color.FromArgb("#2A4365") : Color.FromArgb("#BEE3F8"));
            }
            else if (isCurrentMonth)
            {
                border.Background = new SolidColorBrush(
                    isDark ? Color.FromArgb("#2C2C2C") : Colors.LightGray);
            }
            else
            {
                border.Background = new SolidColorBrush(
                    isDark ? Color.FromRgba(255, 255, 255, 20) : Color.FromRgba(211, 211, 211, 120));
            }

            dateIterator = dateIterator.AddDays(1);
        }
    }
}