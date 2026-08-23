using CtuApp.Models;
using Microsoft.Maui.Controls.Maps;
using Microsoft.Maui.Maps;
using System.Diagnostics;
using Microsoft.Maui.ApplicationModel;
using Microsoft.Maui.Devices.Sensors;

namespace CtuApp;

public partial class MapPage : ContentPage
{
    private readonly HttpClient _httpClient;
    private const string BaseUrl = MauiProgram.ApiBaseUrl;

    private string _currentWebUrl = string.Empty;
    private double _yBase;
    private double _lastTotalY;
    private DateTime _panStartTime;
    private List<Pin> VsechnyPiny = new List<Pin>();
    private double _eventLatitude = 0;
    private double _eventLongitude = 0;

    public MapPage(HttpClient httpClient)
    {
        InitializeComponent();
        _httpClient = httpClient;
        CTUMap.HandlerChanged += OnMapHandlerChanged;
    }

    private void OnMapHandlerChanged(object sender, EventArgs e)
    {
        try
        {
#if ANDROID
            var mapHandler = CTUMap.Handler as Microsoft.Maui.Maps.Handlers.MapHandler;
            if (mapHandler?.PlatformView is Android.Gms.Maps.MapView nativeMapView)
            {
                nativeMapView.GetMapAsync(new MapCallBack(OnGoogleMapReady));
            }
#endif
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"CRITICAL MAP ERROR: {ex.Message}");
        }
    }
#if ANDROID
    private void OnGoogleMapReady(Android.Gms.Maps.GoogleMap googleMap)
    {
        bool isDark = Application.Current.RequestedTheme == AppTheme.Dark;
        if (isDark)
        {
            try
            {
                using var stream = Platform.CurrentActivity.Assets.Open("map_style.json");
                using var reader = new StreamReader(stream);
                var jsonStyle = reader.ReadToEnd();
                googleMap.SetMapStyle(new Android.Gms.Maps.Model.MapStyleOptions(jsonStyle));
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Chyba stylu mapy: {ex.Message}");
            }
        }
    }

    private class MapCallBack : Java.Lang.Object, Android.Gms.Maps.IOnMapReadyCallback
    {
        private readonly Action<Android.Gms.Maps.GoogleMap> _callback;
        public MapCallBack(Action<Android.Gms.Maps.GoogleMap> callback) => _callback = callback;
        public void OnMapReady(Android.Gms.Maps.GoogleMap googleMap) => _callback?.Invoke(googleMap);
    }
#endif

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        var status = await Permissions.CheckStatusAsync<Permissions.LocationWhenInUse>();
        if (status != PermissionStatus.Granted)
        {
            status = await Permissions.RequestAsync<Permissions.LocationWhenInUse>();
        }
        if (status != PermissionStatus.Granted)
        {
            return;
        }
        // 1. Kontrola oprávnìní
        var vsechnyAkce = await NactiAkceZBackendu();

        CTUMap.Pins.Clear();
        VsechnyPiny.Clear();

        // Zjistíme reálný stav tlačítek podle jejich aktuálního obrázku
        bool showRok1 = Filtr_1_rocnik.Source?.ToString().Contains("filter_selected") == true;
        bool showRok2 = Filtr_2_rocnik.Source?.ToString().Contains("filter_selected") == true;
        bool showRok3 = Filtr_3_rocnik.Source?.ToString().Contains("filter_selected") == true;

        foreach (var akce in vsechnyAkce)
        {
            var pin = new CustomPinModel
            {
                Label = akce.Nazev,
                Location = akce.Pozice,
                BindingContext = akce,
                RocnikAkce = akce.Rocnik
            };
            pin.MarkerClicked += OnPinMarkerClicked;

            VsechnyPiny.Add(pin);

            // Přidáme na mapu jen ty piny, jejichž ročník má aktuálně zakliknutý filtr
            if (akce.Rocnik == "1" && showRok1) CTUMap.Pins.Add(pin);
            else if (akce.Rocnik == "2" && showRok2) CTUMap.Pins.Add(pin);
            else if (akce.Rocnik == "3" && showRok3) CTUMap.Pins.Add(pin);
        }
        // 3. Zamìøení mapy na naètená data (Ostrava/ÈR)
        if (vsechnyAkce.Any())
        {
            var span = MapSpan.FromCenterAndRadius(
                new Location(49.7439, 15.3386),
                Distance.FromKilometers(300)
            );
            CTUMap.MoveToRegion(span);
        }
        bool hasSeenTutorial = Preferences.Get("HasSeenMapTutorial", false);
        TutorialOverlay.IsVisible = !hasSeenTutorial;
    }
    private void OnTutorialDismissed(object sender, EventArgs e)
    {
        Preferences.Set("HasSeenMapTutorial", true);
        TutorialOverlay.IsVisible = false;
    }
    private async Task<List<AkceModel>> NactiAkceZBackendu()
    {
        string fileName = "akce_cache.json";
        string targetPath = Path.Combine(FileSystem.AppDataDirectory, fileName);

        string url = $"{BaseUrl}/Akce";

        try
        {
            // 1. Pokus o stažení èerstvých dat
            var response = await _httpClient.GetAsync(url);
            if (response.IsSuccessStatusCode)
            {
                var json = await response.Content.ReadAsStringAsync();

                // 2. Uložení do lokálního souboru (Cache)
                await File.WriteAllTextAsync(targetPath, json);

                Debug.WriteLine("Data úspìšnì stažena a uložena do cache.");
                return DeserializujAkce(json);
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Chyba sítì: {ex.Message}. Zkouším naèíst cache...");
        }

        // 3. Fallback: Pokud se stažení nepovedlo, koukneme na disk
        if (File.Exists(targetPath))
        {
            string lokaniJson = await File.ReadAllTextAsync(targetPath);
            Debug.WriteLine("Naèítám data z lokální cache (offline režim).");
            return DeserializujAkce(lokaniJson);
        }

        return new List<AkceModel>();
    }

    // Pomocná metoda, a nemáš v kódu duplicity
    private List<AkceModel> DeserializujAkce(string json)
    {
        return System.Text.Json.JsonSerializer.Deserialize<List<AkceModel>>(json,
            new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new List<AkceModel>();
    }

    private void OnYearFilterClicked(object sender, EventArgs e)
    {
        if (sender is ImageButton btn)
        {
            bool wasSelected = btn.Source.ToString().Contains("filter_selected.png");
            btn.Source = wasSelected ? "filter_unselected.png" : "filter_selected.png";

            PinFilter(btn.StyleId, !wasSelected);
        }
    }

    private void PinFilter(string rocnik, bool show)
    {
        foreach (var pin in VsechnyPiny.Where(p => ((AkceModel)p.BindingContext).Rocnik == rocnik))
        {
            if (show)
            {
                if (!CTUMap.Pins.Contains(pin))
                {
                    CTUMap.Pins.Add(pin);
                }
            }
            else
            {
                CTUMap.Pins.Remove(pin);
            }
        }
    }
    private async void OnPanUpdated(object sender, PanUpdatedEventArgs e)
    {
        switch (e.StatusType)
        {
            case GestureStatus.Started:
                _yBase = Sheet.TranslationY;
                _panStartTime = DateTime.Now;
                _lastTotalY = 0; // Reset
                break;

            case GestureStatus.Running:
                _lastTotalY = e.TotalY; // Tady si ukládáme reálný posun
                Sheet.TranslationY = Math.Max(0, _yBase + e.TotalY);
                break;

            case GestureStatus.Completed:
                var elapsedMs = (DateTime.Now - _panStartTime).TotalMilliseconds;

                // POUŽIJEME _lastTotalY, protože e.TotalY je tady pravdìpodobnì 0
                double velocity = Math.Abs(_lastTotalY / elapsedMs);

                // 0.5 px/ms je zlatý standard pro švih (flick)
                bool isFlick = velocity > 0.5;

                // Logika zavøení (smìr dolù: _lastTotalY > 0)
                if (_lastTotalY > 0 && (isFlick || Sheet.TranslationY > 400))
                {
                    await Sheet.TranslateTo(0, this.Height, 200, Easing.CubicIn);
                    Sheet.IsVisible = false;
                }
                // Logika otevøení (smìr nahoru: _lastTotalY < 0)
                else if (_lastTotalY < 0 && (isFlick || Sheet.TranslationY < 400))
                {
                    await Sheet.TranslateTo(0, 0, 250, Easing.CubicOut);
                }
                else
                {
                    await Sheet.TranslateTo(0, _yBase, 150, Easing.CubicOut);
                }
                break;
        }
    }
    private async void OnPinMarkerClicked(object sender, PinClickedEventArgs e)
    {
        // Zabráníme otevøení nativního info okna
        e.HideInfoWindow = true;

        if (sender is Pin pin && pin.BindingContext is AkceModel akce)
        {
            SheetTitle.Text = akce.Nazev;
            SheetDescription.Text = akce.Popis;
            SheetImage.Source = akce.ObrazekUrl;
            _currentWebUrl = akce.WebUrl;
            _eventLatitude = akce.Lat;
            _eventLongitude = akce.Lng;
            SheetDate.Text = akce.Datum.ToString("dddd, d. MMMM");
            // --- LOGIKA STAVU AKCE V BOTTOM SHEETU ---
            DateTime now = DateTime.Now;

            // 1. Zajištění správného časového pásma (ošetření UTC -> Local)
            DateTime eventStart = akce.Datum;
            if (eventStart.Kind == DateTimeKind.Unspecified)
            {
                eventStart = DateTime.SpecifyKind(eventStart, DateTimeKind.Utc);
            }
            eventStart = eventStart.ToLocalTime();

            // Odhad trvání akce (protože nemáme konec z DB)
            TimeSpan assumedDuration = TimeSpan.FromHours(1.5);
            DateTime assumedEnd = eventStart.Add(assumedDuration);

            if (now > assumedEnd)
            {
                SheetStatusBadge.BackgroundColor = Color.FromArgb("#808080");
                SheetStatusLabel.Text = "PROBĚHLO";
                SheetStatusBadge.IsVisible = true;
            }
            else if (now >= eventStart && now <= assumedEnd)
            {
                SheetStatusBadge.BackgroundColor = Color.FromArgb("#4CAF50");
                SheetStatusLabel.Text = "PRÁVĚ PROBÍHÁ";
                SheetStatusBadge.IsVisible = true;
            }
            else if (eventStart.Date == now.Date)
            {
                SheetStatusBadge.BackgroundColor = Color.FromArgb("#FFC107");

                var timeToStart = eventStart - now;

                // Upraveno zobrazování textu pro lepší UX
                if (timeToStart.TotalHours < 1)
                {
                    SheetStatusLabel.Text = $"ZA {timeToStart.Minutes} MIN";
                }
                else
                {
                    SheetStatusLabel.Text = $"ZA {(int)timeToStart.TotalHours} H {timeToStart.Minutes} M";
                }

                SheetStatusBadge.IsVisible = true;
            }
            else if (eventStart.Date == now.Date.AddDays(1))
            {
                SheetStatusBadge.BackgroundColor = Color.FromArgb("#Dac1ff");
                SheetStatusLabel.Text = "ZÍTRA";
                SheetStatusBadge.IsVisible = true;
            }
            else
            {
                SheetStatusBadge.IsVisible = false;
            }
            Sheet.IsVisible = true;
            // Animace vysunutí
            await Sheet.TranslateTo(0, this.Height * 0.818, 250, Easing.SpringOut);
        }
    }
    private async void OnWebButtonClicked(object sender, EventArgs e)
    {
        if (!string.IsNullOrEmpty(_currentWebUrl))
        {
            // Otevøe systémový prohlížeè s danou adresou
            await Launcher.OpenAsync(_currentWebUrl);
        }
    }
    public async void OnNavigateButtonClicked(object sender, EventArgs e)
    {
        try
        {
            var location = new Location(_eventLatitude, _eventLongitude);
            var options = new MapLaunchOptions
            {
                Name = SheetTitle.Text,
                NavigationMode = NavigationMode.Walking
            };

            await Microsoft.Maui.ApplicationModel.Map.OpenAsync(location, options);
        }
        catch (Exception ex)
        {
            // Fallback pro případ, že systém nemá mapovou aplikaci, 
            // nebo se to na nějakém zařízení rozbije. Otevře to v prohlížeči.
            var fallbackUrl = $"https://www.google.com/maps/dir/?api=1&destination={_eventLatitude.ToString(System.Globalization.CultureInfo.InvariantCulture)},{_eventLongitude.ToString(System.Globalization.CultureInfo.InvariantCulture)}";
            await Browser.OpenAsync(fallbackUrl, BrowserLaunchMode.SystemPreferred);
        }
    }
}