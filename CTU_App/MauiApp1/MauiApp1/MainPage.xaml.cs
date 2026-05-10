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
        // Názvy dnů se nikdy nemění, postavíme je jednou při startu a hotovo.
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
                TextColor = isDark ? Color.FromArgb("#a9a9a9") : Colors.Black,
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
        // Timer jen založíme a spustíme, to UI neblokuje.
        FireContainer.SizeChanged += (s, e) => UpdateFireProgress();

        var timer = Application.Current.Dispatcher.CreateTimer();
        timer.Interval = TimeSpan.FromSeconds(30); // 30s je dobrý kompromis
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
            // Tady můžeš specifikovat další nastavení pro Android
        };
#endif
        // 1. NAČTENÍ TVRDÝCH DAT Z DATABÁZE
        lastReadingDay = Preferences.Get("lastReadingDay", DateTime.Today.AddDays(-1));
        dayStreak = Preferences.Get("dayStreak", 0);
        StreakFrezes = Preferences.Default.Get("StreakFreezes", 1); // Zde dostaneš ten první startovní hasičák!
        string savedReadDays = Preferences.Get("readDays", "[]");
        var deserializedDays = JsonSerializer.Deserialize<List<DateTime>>(savedReadDays);
        if (deserializedDays != null)
        {
            readDays.Clear();
            readDays.AddRange(deserializedDays);
        }
        int missedDays = (DateTime.Today - lastReadingDay.Date).Days - 1;

        // 2. JEDINÝ ZÁSAH NA POZADÍ: Pokud propásl víc dní, než má hasičáků, oheň je mrtvý.
        // Zmizela odsud ta "else" větev. Hasičáky se tu už NEODEČÍTAJÍ!
        if (missedDays > StreakFrezes)
        {
            dayStreak = 0;
            Preferences.Default.Set("dayStreak", 0);
        }

        // 3. PŘIDÁVAČ HASIČÁKŮ (zkontroluje, zda neuběhlo 50 dní)
        StreakfrezeAdder();

        // 4. OPRAVA UI (Problém 1): Tady natvrdo propíšeme aktuální čísla na obrazovku 
        // JEŠTĚ PŘEDTÍM, než uživatel vůbec na něco klikne.
        DayStreakText.Text = dayStreak.ToString();
        StreakFreezeText.Text = StreakFrezes.ToString();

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
        }); ;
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

        // 2. Pozice ohně (Proporcionální 0.9 vpravo -> 0.1 vlevo)
        double newFireImageX = 0.9 - (0.8 * fireProgress);

        // 3. PIXELOVÁ MATEMATIKA (Sjednocení souřadnic)
        double w = FireContainer.Width;
        if (w <= 0)
        {
            return; // Pokud se apka ještě nevykreslila
        }

        // Kde přesně je STŘED knihy v pixelech (Kniha je na 0.1, široká 80)
        double bookCenter = ((w - 80) * 0.1) + 40;

        // Kde přesně je STŘED ohně v pixelech (Oheň je na newFireImageX, široký 60)
        double fireCenter = ((w - 60) * newFireImageX) + 30;

        // Šířka čáry je vzdálenost mezi středy
        double lineLength = fireCenter - bookCenter;
        if (lineLength < 0)
        {
            lineLength = 0;
        }

        // 4. Update vizuálu
        FireImage.Scale = 1 + (fireProgress * 0.9);
        AbsoluteLayout.SetLayoutBounds(FireImage, new Rect(newFireImageX, 0.55, 60, 60));

        // Čára začíná na středu knihy a táhne se k ohni
        AbsoluteLayout.SetLayoutBounds(FireLine, new Rect(bookCenter, 91, lineLength, 3));

        // 5. Gradient (vypočítaný z hodin)
        float gradientPos = (DateTime.Now.Hour < 16) ? (float)DateTime.Now.Minute / 960f : 1f;
        BlackStop.Offset = 0.6f - (0.5f * gradientPos);
    }
    private void ScheduleDailyReminder()
    {
        if (dayStreak == 1)
        {
            notification100Description = $"Dnes jsi ještě nečetl, přečti si aspoň kousek ať nepřijdeš o {dayStreak} den tvého úsilí";
        }
        else if (dayStreak >= 2 && dayStreak <= 4)
        {
            notification100Description = $"Dnes jsi ještě nečetl, přečti si aspoň kousek ať nepřijdeš o {dayStreak} dny tvého úsilí";
        }
        else
        {
            notification100Description = $"Dnes jsi ještě nečetl, přečti si aspoň kousek ať nepřijdeš o {dayStreak} dní tvého úsilí";
        }
        var notifyTime100 = DateTime.Today.AddHours(19);
        if (notifyTime100 < DateTime.Now)
        {
            notifyTime100 = notifyTime100.AddDays(1);
        }

        {
            var request = new NotificationRequest
            {
                NotificationId = 100,
                Title = "Čas na čtení! 📖",
                Description = notification100Description,
                Android = new AndroidOptions
                {
                    IconSmallName = new AndroidIcon("notif_large_icon")
                },
                Schedule = new NotificationRequestSchedule
                {
                    NotifyTime = notifyTime100, // každý den v 19:00
                    RepeatType = NotificationRepeat.Daily // opakovat každý den
                }
            };
            LocalNotificationCenter.Current.Cancel(100);
            LocalNotificationCenter.Current.Show(request);
        }
        if (StreakFrezes != 0)
        {
            var notifyTime101 = DateTime.Today.AddHours(20).AddMinutes(30);
            if (notifyTime101 < DateTime.Now)
            {
                notifyTime101 = notifyTime101.AddDays(1);
            }

            notification101Description = "Neboj, dneska tě zachrání hasičák, ale zítra tomu už tak být nemusí";
            var request = new NotificationRequest
            {
                NotificationId = 101,
                Title = "Ještě že máš hasičák🧯",
                Description = notification101Description,
                Android = new AndroidOptions
                {
                    IconSmallName = new AndroidIcon("notif_small_icon")
                },
                Schedule = new NotificationRequestSchedule
                {
                    NotifyTime = notifyTime101,// každý den v 20:30
                    RepeatType = NotificationRepeat.Daily // opakovat každý den
                }
            };
            LocalNotificationCenter.Current.Cancel(101);
            LocalNotificationCenter.Current.Show(request);
        }
    }
    private void StreakfrezeAdder()
    {
        if (!Preferences.Default.ContainsKey("lastFreezeAdded"))
        {
            Preferences.Default.Set("lastFreezeAdded", DateTime.Today);
        }
        // 1. Načíst poslední datum přidání (pokud neexistuje, nastavíme dnešek)
        lastFreezeStreakAdded = Preferences.Default.Get("lastFreezeAdded", DateTime.Today);

        // 3. Spočítáme rozdíl ve dnech
        int daysSinceLastFreeze = (DateTime.Today - lastFreezeStreakAdded.Date).Days;

        // 4. Uběhlo 50 nebo více dní? Nadělujeme!
        if (daysSinceLastFreeze >= 50)
        {
            StreakFrezes++;
            Preferences.Default.Set("StreakFreezes", StreakFrezes); // Tvrdé uložení žolíka
            Preferences.Default.Set("lastFreezeAdded", DateTime.Today); // Resetujeme stopky na dnešek
            StreakFreezeText.Text = StreakFrezes.ToString();
        }
    }
    private void OnReadButtonClicked(object sender, EventArgs e)
    {
        // 1. Záchyt: Dnes už četl, neděláme nic
        if (lastReadingDay.Date == DateTime.Today)
        {
            return;
        }

        // Spočítáme, kolik nocí reálně prospal bez čtení
        int missedDays = (DateTime.Today - lastReadingDay.Date).Days - 1;
        if (missedDays == 0)
        {
            // Včera četl, ideální stav
            dayStreak++;
        }
        else if (missedDays > 0 && missedDays <= StreakFrezes)
        {
            // Prospal to, ale inventář ho zachrání
            dayStreak++;

            // TADY TEPRVE REÁLNĚ ODEČTEME HASIČÁK AŽ PO KLIKNUTÍ! 🧯
            StreakFrezes -= missedDays;
        }
        else
        {
            // Prospal to a nemá dost hasičáků. Oheň umírá.
            dayStreak = 1; // Začíná nový streak (protože dnes zrovna přečetl)
        }

        lastReadingDay = DateTime.Today;

        Preferences.Set("dayStreak", dayStreak);
        Preferences.Set("lastReadingDay", lastReadingDay);
        Preferences.Set("StreakFreezes", StreakFrezes); // TOHLE JE KLÍČOVÉ!

        if (dayStreak <= 9)
        {
            BookImage.Source = "closed_book.png";
            BookImage.WidthRequest = 100;
            BookImage.HeightRequest = 150;
            BookImage.ScaleX = -1;
        }
        else if (dayStreak >= 10)
        {
            BookImage.Source = "opened_book.png";
            BookImage.WidthRequest = 100;
            BookImage.HeightRequest = 150;
            BookImage.ScaleX = 1;
            DayStreakText.RotationX = 0;
            DayStreakText.RotationY = 0;
        }

        DayStreakText.Text = dayStreak.ToString();
        StreakFreezeText.Text = StreakFrezes.ToString();

        if (!readDays.Contains(DateTime.Today))
        {
            readDays.Add(DateTime.Today);
        }

        string json = JsonSerializer.Serialize(readDays);
        Preferences.Set("readDays", json);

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
        if (CalendarMonth == 1)
        {
            CalendarMonth = 12;
            CalendarYear--;
        }
        else
        {
            CalendarMonth--;
        }
        Month_Year.Text = $"{monthNames[CalendarMonth - 1]} {CalendarYear}";
        DrawCalendar(CalendarYear, CalendarMonth);
    }
    private void OnNextMonth(object sender, EventArgs e)
    {
        if (CalendarMonth == 12)
        {
            CalendarMonth = 1;
            CalendarYear++;
        }
        else
        {
            CalendarMonth++;
        }
        Month_Year.Text = $"{monthNames[CalendarMonth - 1]} {CalendarYear}";
        DrawCalendar(CalendarYear, CalendarMonth);
    }
    private void DrawCalendar(int year, int month)
    {
        DateTime firstDayOfMonth = new(year, month, 1);
        int daysInMonth = DateTime.DaysInMonth(year, month);
        int offset = ((int)firstDayOfMonth.DayOfWeek + 6) % 7;
        DateTime dateIterator = firstDayOfMonth.AddDays(-offset);

        // TADY je ten trik: Jeden řádek, který zjistí téma systému
        bool isDark = Application.Current.RequestedTheme == AppTheme.Dark;

        int totalNeededCells = offset + daysInMonth;
        bool needsSixthRow = totalNeededCells > 35;

        for (int i = 0; i < 42; i++)
        {
            var border = _calendarCells[i];
            var label = (Label)border.Content;
            bool isCurrentMonth = dateIterator.Month == month;

            // TADY se musí hasRead počítat pro každý den znovu!
            bool hasRead = readDays.Contains(dateIterator.Date);

            if (i >= 35 && !needsSixthRow)
            {
                border.IsVisible = false;
                // Nezapomeň i tady posunout iterator, i když je border skrytý
                dateIterator = dateIterator.AddDays(1);
                continue;
            }
            border.IsVisible = true;

            label.Text = dateIterator.Day.ToString();
            // V Dark Modu bílý text, v Light černý
            label.TextColor = isDark ? Color.FromArgb("#a9a9a9") : Colors.Black;
            label.FontAttributes = isCurrentMonth ? FontAttributes.Bold : FontAttributes.None;

            border.Opacity = isCurrentMonth ? 1.0 : 0.5;
            // Rámeček pro dnešek: V Dark Modu bílý, v Light černý
            border.Stroke = (dateIterator.Date == DateTime.Today) ? (isDark ? Color.FromArgb("#a9a9a9") : Colors.Black) : Colors.Transparent;
            border.StrokeThickness = (dateIterator.Date == DateTime.Today) ? 2 : 0;

            // LOGIKA BAREV
            if (hasRead)
            {
                border.Background = new SolidColorBrush(isDark ? Color.FromArgb("#1D711C") : Color.FromArgb("#38d435"));
            }
            else if (isCurrentMonth)
            {
                // Pokud jsi v Light Modu, použij LightGray, jinak tu tvou tmavou #2C2C2C
                border.Background = new SolidColorBrush(isDark ? Color.FromArgb("#2C2C2C") : Colors.LightGray);
            }
            else
            {
                // Cizí měsíce v Dark Modu skoro neviditelné, v Light šedé
                border.Background = new SolidColorBrush(isDark ? Color.FromRgba(255, 255, 255, 20) : Color.FromRgba(211, 211, 211, 120));
            }

            dateIterator = dateIterator.AddDays(1);
        }
    }
    private async void OnMapButtonClicked(object sender, EventArgs e)
    {
        // Dvě lomítka říkají: "Vyčisti historii a ukaž MapPage jako hlavní stránku"
        await Shell.Current.GoToAsync("//MapPage");
    }

    private async void OnHomeButtonClicked(object sender, EventArgs e)
    {

    }

    private async void OnBookDatingButtonClicked(object sender, EventArgs e)
    {
        await Shell.Current.GoToAsync("//BookDatingPage");
    }

    private async void OnMojeKnihyButtonClicked(object sender, EventArgs e)
    {
        await Shell.Current.GoToAsync("//MojeKnihyPage");
    }
}