using Microsoft.Maui;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using System.Text.Json;
namespace CtuApp;

public partial class MainPage : ContentPage
{
    int dayStreak = 0;
    DateTime lastReadingDay;
    int CalendarYear = DateTime.Today.Year;
    int CalendarMonth = DateTime.Today.Month;
    string[] monthNames = { "Leden", "Únor", "Březen", "Duben", "Květen", "Červen", "Červenec", "Srpen", "Září", "Říjen", "Listopad", "Prosinec" };
    List<DateTime> readDays = new List<DateTime>();
    double fireProgress = 0;
    double RemainingFireLine;
    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await Permissions.RequestAsync<Permissions.LocationWhenInUse>();
    }
    public MainPage()
    {
        InitializeComponent();

        // Načteme streak a poslední den
        dayStreak = Preferences.Get("dayStreak", 0);
        lastReadingDay = Preferences.Get("lastDay", DateTime.Today.AddDays(-1));

        // Načteme uložené dny
        string savedDaysJson = Preferences.Get("readDays", "[]");
        readDays = JsonSerializer.Deserialize<List<DateTime>>(savedDaysJson) ?? new List<DateTime>();

        DayStreakText.Text = dayStreak.ToString();

        Month_Year.Text = $"{monthNames[CalendarMonth -1]} {CalendarYear}";
        // Vykreslíme kalendář
        DrawCalendar(DateTime.Today.Year, DateTime.Today.Month);
        var timer = Application.Current.Dispatcher.CreateTimer();
        timer.Interval = TimeSpan.FromSeconds(10);
        timer.Tick += (s, e) => UpdateFireProgress();
        timer.Start();
        string[] dayNames = { "Po", "Út", "St", "Čt", "Pá", "So", "Ne" };
        for (int c = 0; c < 7; c++)
        {
            DaysGrid.Add(new Label
            {
                Text = dayNames[c],
                FontSize = 14,
                HorizontalOptions = LayoutOptions.Center,
                VerticalOptions = LayoutOptions.Center,
                TextColor = Colors.Black,
                FontAttributes = FontAttributes.Bold
            }, c, 0);
        }
        UpdateFireProgress();
    }
    private void UpdateFireProgress()
    {
        if (lastReadingDay == DateTime.Today)
        {
            FireImage.IsVisible = false;
            return;
        }
        else
        {
            FireImage.IsVisible = true;
            // kolik dne už uběhlo
            fireProgress = DateTime.Now.TimeOfDay.TotalSeconds / TimeSpan.FromDays(1).TotalSeconds;
            fireProgress = Math.Clamp(fireProgress, 0, 1);

            // Posun ohně z pravé (0.9) doleva (0.1)
            double startFireImageX = 0.9;
            double endFireImageX = 0.1;
            double newFireImageX = startFireImageX - (startFireImageX - endFireImageX) * fireProgress;
            double startFireLineX = 0.43;
            double endFireLineX = 0.1;
            double newFireLineX = startFireLineX - (startFireLineX - endFireLineX) * fireProgress;

            // Zvětšení plamene
            double newScale = 1 + fireProgress * 0.9;

            //Vypocet velikosti cary
            RemainingFireLine = (1 - fireProgress) * 0.6;
            // Aktualizace pozice a velikosti
            AbsoluteLayout.SetLayoutBounds(FireImage, new Rect(newFireImageX, 0.55, 60, 60));
            FireImage.Scale = newScale;
            AbsoluteLayout.SetLayoutBounds(FireLine, new Rect(newFireLineX, 0.4,RemainingFireLine,3));
            float startFireLineGradientX = 0.9f;
            float endFireLineGradientX = 0.1f;
            float fireLineGradientProgress;
            if (DateTime.Now.Hour < 16)
            {
                fireLineGradientProgress = DateTime.Now.Minute/960;
            }
            else
            {
                fireLineGradientProgress = 1;
            }
            float newFireLineGradientX = startFireLineGradientX - (startFireLineGradientX - endFireLineGradientX) * fireLineGradientProgress;
            BlackStop.Offset = newFireLineGradientX;
        }
    }

    private void OnReadButtonClicked(object sender, EventArgs e)
    {
        if (lastReadingDay == DateTime.Today) return; // už dnes bylo čteno

        if (lastReadingDay == DateTime.Today.AddDays(-1))
            dayStreak++;
        else
            dayStreak = 1;

        lastReadingDay = DateTime.Today;
        DayStreakText.Text = dayStreak.ToString();

        Preferences.Set("dayStreak", dayStreak);
        Preferences.Set("lastDay", lastReadingDay);

        if (!readDays.Contains(DateTime.Today))
            readDays.Add(DateTime.Today);

        string json = JsonSerializer.Serialize(readDays);
        Preferences.Set("readDays", json);

        DrawCalendar(DateTime.Today.Year, DateTime.Today.Month);
        UpdateFireProgress();
    }
    private void OnPreviousMonth (object sender, EventArgs e)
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
        Month_Year.Text = $"{monthNames[CalendarMonth-1]} {CalendarYear}";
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
        CalendarGrid.Children.Clear();
        CalendarGrid.ColumnDefinitions.Clear();
        CalendarGrid.RowDefinitions.Clear();

        // 7 sloupců (dny v týdnu)
        for (int c = 0; c < 7; c++)
            CalendarGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        int daysInMonth = DateTime.DaysInMonth(year, month);
        int firstDayWeekday = (int)new DateTime(year, month, 7).DayOfWeek;

        // vypočteme počet řádků
        int totalCells = daysInMonth + firstDayWeekday + 7;
        int rows = (int)Math.Ceiling(totalCells / 7.0)+1;
        for (int r = 0; r < rows; r++)
            CalendarGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        
        // Vykreslíme dny
        int day = 1;
        for (int r = 1; r < rows; r++)
        {
            for (int c = 0; c < 7; c++)
            {
                if (r == 1 && c < firstDayWeekday)
                    continue; // prázdná buňka před prvním dnem

                if (day > daysInMonth)
                    break;

                DateTime currentDate = new DateTime(year, month, day);
                var border = new Border
                {
                    Stroke = Colors.Transparent,
                    StrokeThickness = 0,
                    Background = new SolidColorBrush(readDays.Contains(currentDate) ? Color.FromArgb("#38d435") : Colors.LightGray),
                    Content = new Label
                    {
                        Text = day.ToString(),
                        HorizontalOptions = LayoutOptions.Center,
                        VerticalOptions = LayoutOptions.Center,
                        TextColor = Colors.Black
                    },
                    WidthRequest = 40,
                    HeightRequest = 40
                };


                CalendarGrid.Add(border, c, r);
                day++;
            }
        }
    }
    private void OnMapButtonClicked(object sender, EventArgs e)
    {
        Navigation.PushAsync(new MapPage());
    }
    private void OnHomeButtonClicked(object sender, EventArgs e)
    {
    }
}
