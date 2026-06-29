using Plugin.LocalNotification;
using Plugin.LocalNotification.AndroidOption;
using System.Text.Json;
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
    string notification100Description = string.Empty;
    string notification101Description = string.Empty;
    int StreakFrezes;
    DateTime lastFreezeStreakAdded;
    readonly List<Border> _calendarCells = [];

    public MainPage()
    {
        InitializeComponent();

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
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await Permissions.RequestAsync<Permissions.LocationWhenInUse>();

        if (await LocalNotificationCenter.Current.AreNotificationsEnabled() == false)
        {
            await LocalNotificationCenter.Current.RequestNotificationPermission();
        }
#if ANDROID
        var androidOptions = new Plugin.LocalNotification.AndroidOption.AndroidOptions
        {
        };
#endif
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
        int missedDays = (DateTime.Today - lastReadingDay.Date).Days - 1;

        // 2. STREAK RESET CHECK
        if (missedDays > StreakFrezes)
        {
            dayStreak = 0;
            Preferences.Default.Set("dayStreak", 0);
        }

        // 3. PŘIDÁVAČ HASIČÁKŮ
        StreakfrezeAdder();

        // 4. OPRAVA UI (Správná inicializace knihy při startu)
        StreakFreezeText.Text = StreakFrezes.ToString();

        if (dayStreak <= 9)
        {
            BookImage.Source = "closed_book.svg";
            BookImage.ScaleX = -1;
            DayStreakTextSingle.IsVisible = true;
            DayStreakDoubleContainer.IsVisible = false;
            DayStreakTextSingle.Text = dayStreak.ToString();
        }
        else if (dayStreak >= 10)
        {
            BookImage.Source = "opened_book.svg";
            BookImage.ScaleX = 1;
            DayStreakTextSingle.IsVisible = false;
            DayStreakDoubleContainer.IsVisible = true;
            DayStreakTens.Text = (dayStreak / 10).ToString();
            DayStreakOnes.Text = (dayStreak % 10).ToString();
        }

        // 5. LOGIKA PRO TLAČÍTKO - Zámek
        if (lastReadingDay.Date == DateTime.Today)
        {
            ReadButton.Text = "Přečteno!";
            ReadButton.IsEnabled = false;
            ReadButton.Opacity = 0.6;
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
    }

    private void UpdateFireProgress()
    {
        if (lastReadingDay == DateTime.Today)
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

        // Vypočítáme reálnou X pozici levého kontejneru (šířka je 130)
        double bookContainerX = (w - 130) * 0.1;

        // Čára musí začít až na pravém okraji knihy (cca 105 pixelů od jejího startu)
        double lineStartX = bookContainerX + 105;
        double fireCenter = ((w - 60) * newFireImageX) + 30;

        // Délka čáry je teď vzdálenost od okraje knihy po oheň
        double lineLength = fireCenter - lineStartX - 25;
        if (lineLength < 0) lineLength = 0;

        // 4. Update vizuálu
        FireImage.Scale = 1 + (fireProgress * 0.9);
        AbsoluteLayout.SetLayoutBounds(FireImage, new Rect(newFireImageX, 0.55, 60, 60));
        AbsoluteLayout.SetLayoutBounds(FireLine, new Rect(lineStartX, 93, lineLength, 3));

        // 5. Gradient (Odstraněn výpočet ofsetu, necháváme jen prázdnou metodu pro případné budoucí využití)
        float gradientPos = (DateTime.Now.Hour < 16) ? (float)DateTime.Now.Minute / 960f : 1f;
    }

    private void ScheduleDailyReminder()
    {
        if (dayStreak == 1)
            notification100Description = $"Plameny se blíží! Přečti si aspoň kousek, ať tvůj {dayStreak} den úsilí nelehne popelem.";
        else if (dayStreak >= 2 && dayStreak <= 4)
            notification100Description = $"Plameny se blíží! Přečti si aspoň kousek, ať tvé {dayStreak} dny úsilí nelehnou popelem.";
        else
            notification100Description = $"Plameny se blíží! Přečti si aspoň kousek, ať tvých {dayStreak} dní úsilí nelehne popelem.";

        var notifyTime100 = DateTime.Today.AddHours(19);
        if (notifyTime100 < DateTime.Now) notifyTime100 = notifyTime100.AddDays(1);

        {
            var request = new NotificationRequest
            {
                NotificationId = 100,
                Title = "Cítíš ten kouř?",
                Description = notification100Description,
                Android = new AndroidOptions { IconSmallName = new AndroidIcon("notif_small_icon") },
                Schedule = new NotificationRequestSchedule
                {
                    NotifyTime = notifyTime100,
                    RepeatType = NotificationRepeat.Daily
                }
            };
            LocalNotificationCenter.Current.Cancel(100);
            LocalNotificationCenter.Current.Show(request);
        }

        if (StreakFrezes != 0)
        {
            var notifyTime101 = DateTime.Today.AddHours(20).AddMinutes(30);
            if (notifyTime101 < DateTime.Now) notifyTime101 = notifyTime101.AddDays(1);

            notification101Description = "Ještě že máš kapku vody! Oheň je uhašen a tvá kniha neshořela. Zítra už ale čti.";
            var request = new NotificationRequest
            {
                NotificationId = 101,
                Title = "Kniha zachráněna",
                Description = notification101Description,   
                Android = new AndroidOptions { IconSmallName = new AndroidIcon("notif_small_icon") },
                Schedule = new NotificationRequestSchedule
                {
                    NotifyTime = notifyTime101,
                    RepeatType = NotificationRepeat.Daily
                }
            };
            LocalNotificationCenter.Current.Cancel(101);
            LocalNotificationCenter.Current.Show(request);
        }
    }

    private void StreakfrezeAdder()
    {
        if (!Preferences.Default.ContainsKey("lastFreezeAdded"))
            Preferences.Default.Set("lastFreezeAdded", DateTime.Today);

        lastFreezeStreakAdded = Preferences.Default.Get("lastFreezeAdded", DateTime.Today);
        int daysSinceLastFreeze = (DateTime.Today - lastFreezeStreakAdded.Date).Days;

        if (daysSinceLastFreeze >= 50)
        {
            StreakFrezes++;
            Preferences.Default.Set("StreakFreezes", StreakFrezes);
            Preferences.Default.Set("lastFreezeAdded", DateTime.Today);
            StreakFreezeText.Text = StreakFrezes.ToString();
        }
    }

    private void OnReadButtonClicked(object sender, EventArgs e)
    {
        if (lastReadingDay.Date == DateTime.Today) return;

        int missedDays = (DateTime.Today - lastReadingDay.Date).Days - 1;
        if (missedDays == 0)
        {
            dayStreak++;
        }
        else if (missedDays > 0 && missedDays <= StreakFrezes)
        {
            dayStreak++;
            StreakFrezes -= missedDays;

            // Proiteruje všechny vynechané dny od posledního čtení a přidá je jako zmrazené
            for (int i = 1; i <= missedDays; i++)
            {
                DateTime missedDate = lastReadingDay.Date.AddDays(i);
                if (!freezedDays.Contains(missedDate))
                {
                    freezedDays.Add(missedDate);
                }
            }
        }
        else
        {
            dayStreak = 1;
        }

        lastReadingDay = DateTime.Today;

        Preferences.Set("dayStreak", dayStreak);
        Preferences.Set("lastReadingDay", lastReadingDay);
        Preferences.Set("StreakFreezes", StreakFrezes);

        if (dayStreak <= 9)
        {
            BookImage.Source = "closed_book.svg";
            BookImage.ScaleX = -1;

            DayStreakTextSingle.IsVisible = true;
            DayStreakDoubleContainer.IsVisible = false;

            DayStreakTextSingle.Text = dayStreak.ToString();
        }
        else if (dayStreak >= 10)
        {
            BookImage.Source = "opened_book.svg";
            BookImage.ScaleX = 1;

            DayStreakTextSingle.IsVisible = false;
            DayStreakDoubleContainer.IsVisible = true;

            DayStreakTens.Text = (dayStreak / 10).ToString();
            DayStreakOnes.Text = (dayStreak % 10).ToString();
        }

        // Starý DayStreakText odstraněn
        StreakFreezeText.Text = StreakFrezes.ToString();

        if (!readDays.Contains(DateTime.Today))
            readDays.Add(DateTime.Today);

        string readJson = JsonSerializer.Serialize(readDays);
        Preferences.Set("readDays", readJson);

        string freezedJson = JsonSerializer.Serialize(freezedDays);
        Preferences.Set("freezedDays", freezedJson);

        ReadButton.IsEnabled = false;
        ReadButton.Text = "Přečteno!";
        ReadButton.Opacity = 0.6;
        LocalNotificationCenter.Current.Cancel(100);
        LocalNotificationCenter.Current.Cancel(101);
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