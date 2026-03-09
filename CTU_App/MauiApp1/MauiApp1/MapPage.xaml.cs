    using Microsoft.Maui.Maps;
    using Microsoft.Maui.Controls.Maps;
    using System.Diagnostics;

    namespace CtuApp;

    public partial class MapPage : ContentPage
    {
        private string _currentWebUrl = string.Empty;
        private double _yBase;
        private double _lastTotalY;
        private DateTime _panStartTime;
        private List<Pin> VsechnyPiny = new List<Pin>();

        public MapPage()
        {
            InitializeComponent();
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
            if (status != PermissionStatus.Granted) return;
            // 1. Kontrola opr·vnÏnÌ
            var vsechnyAkce = await NactiAkceZBackendu();

            CTUMap.Pins.Clear();
            VsechnyPiny.Clear();

            foreach (var akce in vsechnyAkce)
            {
                var pin = new Pin
                {
                    Label = akce.Nazev,
                    Location = akce.Pozice, // Pouûije tu naöi pomocnou vlastnost
                    BindingContext = akce
                };
                pin.MarkerClicked += OnPinMarkerClicked;

                VsechnyPiny.Add(pin);
                if (akce.Rocnik == "3") CTUMap.Pins.Add(pin);
        }
            // 3. ZamÏ¯enÌ mapy na naËten· data (Ostrava/»R)
            if (vsechnyAkce.Any())
            {
                var span = MapSpan.FromCenterAndRadius(
                    new Location(49.7439, 15.3386),
                    Distance.FromKilometers(300)
                );
                CTUMap.MoveToRegion(span);
            }
        }
    private async Task<List<Akce>> NactiAkceZBackendu()
    {
        string fileName = "akce_cache.json";
        string targetPath = Path.Combine(FileSystem.AppDataDirectory, fileName);

        using var client = new HttpClient();
        string url;

#if DEBUG
        url = "http://10.180.10.38:5000/api/Akce";
#else
        url = "https://cvm.vzdyonline.cz/api/akce";
#endif

        try
        {
            // 1. Pokus o staûenÌ Ëerstv˝ch dat
            var response = await client.GetAsync(url);
            if (response.IsSuccessStatusCode)
            {
                var json = await response.Content.ReadAsStringAsync();

                // 2. UloûenÌ do lok·lnÌho souboru (Cache)
                await File.WriteAllTextAsync(targetPath, json);

                Debug.WriteLine("Data ˙spÏönÏ staûena a uloûena do cache.");
                return DeserializujAkce(json);
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Chyba sÌtÏ: {ex.Message}. ZkouöÌm naËÌst cache...");
        }

        // 3. Fallback: Pokud se staûenÌ nepovedlo, koukneme na disk
        if (File.Exists(targetPath))
        {
            string lokaniJson = await File.ReadAllTextAsync(targetPath);
            Debug.WriteLine("NaËÌt·m data z lok·lnÌ cache (offline reûim).");
            return DeserializujAkce(lokaniJson);
        }

        return new List<Akce>();
    }

    // Pomocn· metoda, aù nem·ö v kÛdu duplicity
    private List<Akce> DeserializujAkce(string json)
    {
        return System.Text.Json.JsonSerializer.Deserialize<List<Akce>>(json,
            new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new List<Akce>();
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
            foreach (var pin in VsechnyPiny.Where(p => ((Akce)p.BindingContext).Rocnik == rocnik))
            {
                if (show)
                {
                    if (!CTUMap.Pins.Contains(pin)) CTUMap.Pins.Add(pin);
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
                    _lastTotalY = e.TotalY; // Tady si ukl·d·me re·ln˝ posun
                    Sheet.TranslationY = Math.Max(0, _yBase + e.TotalY);
                    break;

                case GestureStatus.Completed:
                    var elapsedMs = (DateTime.Now - _panStartTime).TotalMilliseconds;

                    // POUéIJEME _lastTotalY, protoûe e.TotalY je tady pravdÏpodobnÏ 0
                    double velocity = Math.Abs(_lastTotalY / elapsedMs);

                    // 0.5 px/ms je zlat˝ standard pro övih (flick)
                    bool isFlick = velocity > 0.5;

                    // Logika zav¯enÌ (smÏr dol˘: _lastTotalY > 0)
                    if (_lastTotalY > 0 && (isFlick || Sheet.TranslationY > 400))
                    {
                        await Sheet.TranslateTo(0, this.Height, 200, Easing.CubicIn);
                        Sheet.IsVisible = false;
                    }
                    // Logika otev¯enÌ (smÏr nahoru: _lastTotalY < 0)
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
            // Zabr·nÌme otev¯enÌ nativnÌho info okna
            e.HideInfoWindow = true;

            if (sender is Pin pin && pin.BindingContext is Akce akce)
            {
                SheetTitle.Text = akce.Nazev;
                SheetDescription.Text = akce.Popis;
                SheetImage.Source = akce.ObrazekUrl;
                _currentWebUrl = akce.WebUrl;
                SheetDate.Text = akce.Datum.ToString("dddd, d. MMMM");
                Sheet.IsVisible = true;
                // Animace vysunutÌ
                await Sheet.TranslateTo(0, this.Height * 0.818, 250, Easing.SpringOut);
            }
        }
        private async void OnWebButtonClicked(object sender, EventArgs e)
        {
            if (!string.IsNullOrEmpty(_currentWebUrl))
            {
                // Otev¯e systÈmov˝ prohlÌûeË s danou adresou
                await Launcher.OpenAsync(_currentWebUrl);
            }
        }
        public async void OnMapClicked(object sender, MapClickedEventArgs e)
        {
            await Sheet.TranslateTo(0, this.Height, 200, Easing.CubicIn);
            Sheet.IsVisible = false;
        }
        private void OnMapButtonClicked(object sender, EventArgs e)
        {
        }
        private async void OnHomeButtonClicked(object sender, EventArgs e)
        {
            await Navigation.PopAsync();
        }
    }
