using CtuApp.Models;
using CtuApp.Services;
using CtuApp.Controls;
using CtuApp.Resources.Strings;
using Microsoft.Maui.ApplicationModel;
using Microsoft.Maui.Controls.Maps;
using Microsoft.Maui.Devices.Sensors;
using Microsoft.Maui.Maps;
using System.ComponentModel;
using System.Diagnostics;
using System.Net;
using System.Text.RegularExpressions;
using System.Threading;

namespace CtuApp;

public partial class MapPage : TabRootPage
{
    private readonly BookApiService _apiService;
    private readonly DataCache _dataCache;
    private readonly HttpClient _httpClient;
    private const string BaseUrl = MauiProgram.ApiBaseUrl;

    private string _currentWebUrl = string.Empty;
    private double _yBase;
    private double _lastTotalY;
    private DateTime _panStartTime;
    private List<Pin> VsechnyPiny = new List<Pin>();
    private double _eventLatitude = 0;
    private double _eventLongitude = 0;

    // Debounce pro virtuální renderování pinů dle VisibleRegion
    private CancellationTokenSource? _pinsRenderCts;

    // Viditelný region se dělí na mřížku ClusterGridSize x ClusterGridSize buněk.
    // Velikost buňky je tak vždy konstantní podíl aktuálního výřezu -> hustota shluků
    // se automaticky přizpůsobuje zoomu (při přiblížení buňky "zmenší" a shluky se rozpadnou na jednotlivé piny).
    private const int ClusterGridSize = 14;

    // Tvrdý práh přiblížení: jakmile je viditelný výřez užší než tento počet stupňů
    // zeměpisné šířky (~5.5 km při 0.05°), shlukování se úplně vypne a vykreslí se
    // vždy jednotlivé piny - i kdyby dvě akce byly prakticky na stejném místě.
    private const double ClusterDisableRegionSpanDegrees = 0.05;

    // Napevno dané filtry v XAMLu (StyleId tlačítek = identifikátor akce)
    private static readonly string[] YearFilterIds = { "1", "2", "3" };

    // Identifikátory právě zapnutých filtrů (ročníky i filtry z DB) – jediný zdroj pravdy
    private readonly HashSet<string> _activeFilters = new(StringComparer.OrdinalIgnoreCase);

    public MapPage(HttpClient httpClient, BookApiService apiService, DataCache dataCache)
    {
        InitializeComponent();
        _httpClient = httpClient;
        _apiService = apiService;
        _dataCache = dataCache;
        CTUMap.HandlerChanged += OnMapHandlerChanged;
        CTUMap.PropertyChanged += OnMapPropertyChanged;

        // Popisky ročníků z resources; výchozí stav napevno daných ročníků se bere z chipů v XAMLu (IsSelected)
        foreach (var btn in new[] { Filtr_1_rocnik, Filtr_2_rocnik, Filtr_3_rocnik })
        {
            btn.Text = string.Format(AppResources.Events_YearTagFormat, btn.StyleId);
            if (btn.IsSelected)
            {
                _activeFilters.Add(btn.StyleId);
            }
        }
    }

    // VisibleRegion je bindable property - její změna (posun/zoom mapy) sem spadne jako PropertyChanged
    private void OnMapPropertyChanged(object sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(Microsoft.Maui.Controls.Maps.Map.VisibleRegion))
        {
            return;
        }

        ScheduleVisiblePinsRender(debounce: true);
    }

    // Zruší předchozí čekající/rozpracovaný render a naplánuje nový (debounce 500 ms u posunu mapy)
    private void ScheduleVisiblePinsRender(bool debounce)
    {
        _pinsRenderCts?.Cancel();
        _pinsRenderCts?.Dispose();
        _pinsRenderCts = new CancellationTokenSource();

        _ = RenderVisiblePinsAsync(debounce, _pinsRenderCts.Token);
    }

    private async Task RenderVisiblePinsAsync(bool debounce, CancellationToken token)
    {
        if (debounce)
        {
            try
            {
                await Task.Delay(500, token);
            }
            catch (TaskCanceledException)
            {
                return;
            }
        }

        if (token.IsCancellationRequested)
        {
            return;
        }

        var region = CTUMap.VisibleRegion;
        if (region == null)
        {
            return;
        }

        // Bounding box z VisibleRegion - jen rychlé Min/Max porovnání, žádný Haversine
        double halfLat = region.LatitudeDegrees / 2;
        double halfLng = region.LongitudeDegrees / 2;

        double minLat = region.Center.Latitude - halfLat;
        double maxLat = region.Center.Latitude + halfLat;
        double minLng = region.Center.Longitude - halfLng;
        double maxLng = region.Center.Longitude + halfLng;

        var visiblePins = VsechnyPiny.Where(p =>
                p.BindingContext is AkceModel a &&
                !string.IsNullOrEmpty(a.Identifikator) &&
                _activeFilters.Contains(a.Identifikator) &&
                p.Location.Latitude >= minLat && p.Location.Latitude <= maxLat &&
                p.Location.Longitude >= minLng && p.Location.Longitude <= maxLng)
            .ToList();

        if (token.IsCancellationRequested)
        {
            return;
        }

        // CPU práce (mřížkové shlukování) probíhá mimo UI vlákno, stejně jako filtrování výše.
        var pinsToRender = BuildClusteredPins(visiblePins, region);

        if (token.IsCancellationRequested)
        {
            return;
        }

        MainThread.BeginInvokeOnMainThread(() =>
        {
            if (token.IsCancellationRequested)
            {
                return;
            }

            CTUMap.Pins.Clear();
            foreach (var pin in pinsToRender)
            {
                CTUMap.Pins.Add(pin);
            }
        });
    }

    // Pomocná třída pro akumulaci pinů spadajících do stejné buňky mřížky (bez opakovaného průchodu seznamem).
    private sealed class ClusterBucket
    {
        public double LatSum;
        public double LngSum;
        public readonly List<Pin> Pins = new();
    }

    // Grid-based clustering: O(n) jeden průchod, žádné vnořené porovnávání vzdáleností mezi piny.
    // Buňka mřížky = pevný zlomek aktuálně viditelného regionu, takže vizuální hustota shluků
    // je napříč zoomy konzistentní (velký region -> velké buňky -> víc shlukování, malý region -> málo/žádné).
    private List<Pin> BuildClusteredPins(List<Pin> visiblePins, MapSpan region)
    {
        if (visiblePins.Count <= 1)
        {
            return visiblePins;
        }

        // Pod tímto přiblížením se nikdy neshlukuje - i hustě nakupené piny se vykreslí zvlášť.
        if (region.LatitudeDegrees <= ClusterDisableRegionSpanDegrees)
        {
            return visiblePins;
        }

        double cellHeight = region.LatitudeDegrees / ClusterGridSize;
        double cellWidth = region.LongitudeDegrees / ClusterGridSize;

        if (cellHeight <= 0 || cellWidth <= 0)
        {
            return visiblePins;
        }

        double minLat = region.Center.Latitude - region.LatitudeDegrees / 2;
        double minLng = region.Center.Longitude - region.LongitudeDegrees / 2;

        var buckets = new Dictionary<(long Row, long Col), ClusterBucket>(visiblePins.Count);

        foreach (var pin in visiblePins)
        {
            long row = (long)Math.Floor((pin.Location.Latitude - minLat) / cellHeight);
            long col = (long)Math.Floor((pin.Location.Longitude - minLng) / cellWidth);
            var key = (row, col);

            if (!buckets.TryGetValue(key, out var bucket))
            {
                bucket = new ClusterBucket();
                buckets[key] = bucket;
            }

            bucket.LatSum += pin.Location.Latitude;
            bucket.LngSum += pin.Location.Longitude;
            bucket.Pins.Add(pin);
        }

        var result = new List<Pin>(buckets.Count);
        foreach (var bucket in buckets.Values)
        {
            if (bucket.Pins.Count == 1)
            {
                // Osamocený bod v buňce - vykreslí se jako běžný pin akce, žádný obal navíc.
                result.Add(bucket.Pins[0]);
                continue;
            }

            int count = bucket.Pins.Count;
            var clusterPin = new ClusterPin
            {
                Location = new Location(bucket.LatSum / count, bucket.LngSum / count),
                Label = string.Format(AppResources.Events_ClusterFormat, count),
                Count = count,
                SourcePins = bucket.Pins
            };
            clusterPin.MarkerClicked += OnClusterPinClicked;

            result.Add(clusterPin);
        }

        return result;
    }

    // Klik na shluk = přiblížení mapy na jeho oblast, dokud se nerozpadne na jednotlivé piny.
    private void OnClusterPinClicked(object sender, PinClickedEventArgs e)
    {
        e.HideInfoWindow = true;

        if (sender is ClusterPin clusterPin)
        {
            // Poloměr zvolen tak, aby výsledný výřez spolehlivě spadl pod ClusterDisableRegionSpanDegrees
            // a shluk se po přiblížení skutečně rozpadl na jednotlivé piny (ne jen na menší shluk).
            var span = MapSpan.FromCenterAndRadius(clusterPin.Location, Distance.FromKilometers(1.5));
            CTUMap.MoveToRegion(span);
        }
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
    private Android.Gms.Maps.GoogleMap? _googleMap;

    private void OnGoogleMapReady(Android.Gms.Maps.GoogleMap googleMap)
    {
        _googleMap = googleMap;
        ApplyMapStyle();
    }
#endif

    // Černobílý styl mapy podle značky: tmavý (map_style.json) / světlý (map_style_light.json)
    private void ApplyMapStyle()
    {
#if ANDROID
        if (_googleMap == null) return;
        bool isDark = Application.Current?.RequestedTheme == AppTheme.Dark;
        try
        {
            using var stream = Platform.CurrentActivity!.Assets!.Open(isDark ? "map_style.json" : "map_style_light.json");
            using var reader = new StreamReader(stream);
            var jsonStyle = reader.ReadToEnd();
            _googleMap.SetMapStyle(new Android.Gms.Maps.Model.MapStyleOptions(jsonStyle));
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Chyba stylu mapy: {ex.Message}");
        }
#endif
    }
#if ANDROID

    private class MapCallBack : Java.Lang.Object, Android.Gms.Maps.IOnMapReadyCallback
    {
        private readonly Action<Android.Gms.Maps.GoogleMap> _callback;
        public MapCallBack(Action<Android.Gms.Maps.GoogleMap> callback) => _callback = callback;
        public void OnMapReady(Android.Gms.Maps.GoogleMap googleMap) => _callback?.Invoke(googleMap);
    }
#endif

    // Styl mapy sleduje motiv i za běhu (Auto/Světlý/Tmavý)
    private void OnThemeChanged(object? sender, AppThemeChangedEventArgs e) => MainThread.BeginInvokeOnMainThread(ApplyMapStyle);

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        Application.Current!.RequestedThemeChanged -= OnThemeChanged;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();

        // Tutoriál hned – před dotazem na polohu a stahováním akcí
        TutorialOverlay.IsVisible = !Preferences.Get("HasSeenMapTutorial", false);

        Application.Current!.RequestedThemeChanged -= OnThemeChanged;
        Application.Current!.RequestedThemeChanged += OnThemeChanged;
        ApplyMapStyle();
        var status = await Permissions.CheckStatusAsync<Permissions.LocationWhenInUse>();
        if (status != PermissionStatus.Granted)
        {
            status = await Permissions.RequestAsync<Permissions.LocationWhenInUse>();
        }
        if (status != PermissionStatus.Granted)
        {
            return;
        }
        try
        {
            await LoadEventsAsync(force: false);
        }
        catch (Exception ex)
        {
            // async void: chyba načtení nesmí ukončit aplikaci
            CrashLog.Write("MapPage.LoadEvents", ex);
        }
    }

    // ── Načtení akcí a filtrů (s cache, bod 11) ─────────────────────────────

    /// <summary>Odkud pochází zobrazený seznam akcí (rozlišení „server nedostupný“ od „žádné akce“).</summary>
    private enum EventsSource { NotLoaded, Network, OfflineFile, None }

    private sealed record EventsSnapshot(List<AkceModel> Events, string Json, EventsSource Source);

    private EventsSource _eventsSource = EventsSource.NotLoaded;
    private string? _renderedEventsJson;
    private string? _renderedFiltersKey;
    private bool _eventsLoading;

    private async Task LoadEventsAsync(bool force)
    {
        // Čerstvá data z cache (přepnutí záložek) → bez sítě a bez nového vytváření pinů
        if (!force
            && _dataCache.TryGetFresh<EventsSnapshot>(DataCache.EventsKey, out var cached) && cached != null
            && _dataCache.TryGetFresh<List<Filter>>(DataCache.EventFiltersKey, out var cachedFilters) && cachedFilters != null)
        {
            ApplyEvents(cached, cachedFilters);
            return;
        }

        // Starší data (po TTL) ukázat hned, síť je jen obnoví
        var stale = _dataCache.GetAny<EventsSnapshot>(DataCache.EventsKey);
        if (stale != null && _renderedEventsJson == null)
            ApplyEvents(stale, _dataCache.GetAny<List<Filter>>(DataCache.EventFiltersKey) ?? new List<Filter>());

        if (_eventsLoading) return;
        _eventsLoading = true;
        SetEventsLoading(true);
        try
        {
            // Akce a filtry stahujeme souběžně
            var akceTask = NactiAkceZBackendu();
            var filtryTask = _apiService.getFiltersFromDB();
            await Task.WhenAll(akceTask, filtryTask);

            var snapshot = await akceTask;
            var filters = await filtryTask;

            // Do cache jen to, co přišlo ze serveru (chyba se nesmí „zapamatovat“ na celé TTL)
            if (snapshot.Source == EventsSource.Network)
            {
                _dataCache.Set(DataCache.EventsKey, snapshot);
                _dataCache.Set(DataCache.EventFiltersKey, filters);
            }
            else if (stale != null)
            {
                // Server nedostupný: zůstat u posledních dat z paměti, jsou novější než soubor
                snapshot = stale;
                filters = _dataCache.GetAny<List<Filter>>(DataCache.EventFiltersKey) ?? filters;
            }

            ApplyEvents(snapshot, filters);
        }
        finally
        {
            _eventsLoading = false;
            SetEventsLoading(false);
        }
    }

    private void SetEventsLoading(bool loading)
    {
        EventsLoaderHost.IsVisible = loading;
        EventsLoader.IsRunning = loading;
    }

    private void ApplyEvents(EventsSnapshot snapshot, List<Filter> filters)
    {
        // Filtry z DB přestavět jen při změně (jinak by se chipy zbytečně vytvářely znovu)
        string filtersKey = string.Join("|", filters.Select(f => $"{f.FilterValue}={f.FilterName}"));
        if (filtersKey != _renderedFiltersKey)
        {
            RenderDbFilters(filters);
            _renderedFiltersKey = filtersKey;
        }

        _eventsSource = snapshot.Source;

        // Piny vytvořit znovu jen když se akce změnily (porovnání JSON ze serveru)
        if (snapshot.Json != _renderedEventsJson)
        {
            bool firstRender = _renderedEventsJson == null;
            RebuildPins(snapshot.Events);
            _renderedEventsJson = snapshot.Json;
            _allEvents = snapshot.Events;

            // Kameru nastavit jen poprvé – při návratu na záložku nebo obnově dat ji uživateli neresetovat
            if (firstRender && snapshot.Events.Any())
            {
                // 3. Zaměření mapy na načtená data (Ostrava/ČR)
                CTUMap.MoveToRegion(MapSpan.FromCenterAndRadius(new Location(49.7439, 15.3386), Distance.FromKilometers(300)));
            }

            // Piny se nevkládají hromadně - render doplní VisibleRegion.PropertyChanged po ustálení kamery.
            // Okamžitý (nedebounced) render zde je pojistka, kdyby se region nezměnil (a event nepřišel).
            ScheduleVisiblePinsRender(debounce: false);
        }

        // Seznam je levný: stav akcí („ZA 5 MIN“, „PROBĚHLO“) se mění s časem
        RefreshEventsList();
    }

    private void RebuildPins(List<AkceModel> vsechnyAkce)
    {
        CTUMap.Pins.Clear();
        foreach (var pin in VsechnyPiny)
            pin.MarkerClicked -= OnPinMarkerClicked;
        VsechnyPiny.Clear();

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
        }
    }

    private void OnTutorialDismissed(object sender, EventArgs e)
    {
        Preferences.Set("HasSeenMapTutorial", true);
        TutorialOverlay.IsVisible = false;
    }
    private async Task<EventsSnapshot> NactiAkceZBackendu()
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
                var akce = DeserializujAkce(json);   // nejdřív ověřit, že JSON je platný

                // 2. Uložení do lokálního souboru (Cache)
                await File.WriteAllTextAsync(targetPath, json);

                Debug.WriteLine("Data úspěšně stažena a uložena do cache.");
                return new EventsSnapshot(akce, json, EventsSource.Network);
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Chyba sítě: {ex.Message}. Zkouším načíst cache...");
        }

        // 3. Fallback: Pokud se stažení nepovedlo, koukneme na disk
        try
        {
            if (File.Exists(targetPath))
            {
                string lokaniJson = await File.ReadAllTextAsync(targetPath);
                Debug.WriteLine("Načítám data z lokální cache (offline režim).");
                return new EventsSnapshot(DeserializujAkce(lokaniJson), lokaniJson, EventsSource.OfflineFile);
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Offline cache akcí nejde přečíst: {ex.Message}");
        }

        return new EventsSnapshot(new List<AkceModel>(), string.Empty, EventsSource.None);
    }

    // Pomocná metoda, a nemáš v kódu duplicity
    private List<AkceModel> DeserializujAkce(string json)
    {
        return System.Text.Json.JsonSerializer.Deserialize<List<AkceModel>>(json,
            new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new List<AkceModel>();
    }

    // Společný handler pro napevno dané ročníky i filtry z DB
    private void OnFilterClicked(object sender, EventArgs e)
    {
        if (sender is not ChipButton btn || string.IsNullOrEmpty(btn.StyleId))
        {
            return;
        }

        bool show = !_activeFilters.Contains(btn.StyleId);
        if (show)
        {
            _activeFilters.Add(btn.StyleId);
        }
        else
        {
            _activeFilters.Remove(btn.StyleId);
        }

        btn.IsSelected = show;

        // Změna filtru mění výslednou množinu pinů - přerenderuje se jen to, co je ve VisibleRegion
        ScheduleVisiblePinsRender(debounce: false);
        RefreshEventsList();
    }

    // Filtry z DB se přidají pod napevno dané ročníky (výchozí stav: vypnuté)
    private void RenderDbFilters(IEnumerable<Filter> filters)
    {
        DbFiltersContainer.Children.Clear();

        var known = new HashSet<string>(YearFilterIds, StringComparer.OrdinalIgnoreCase);
        foreach (var filter in filters)
        {
            if (string.IsNullOrWhiteSpace(filter.FilterValue) || string.IsNullOrWhiteSpace(filter.FilterName))
            {
                continue;
            }

            // Přeskočí duplicity i případné "1"/"2"/"3" z DB, ty už v panelu jsou
            if (!known.Add(filter.FilterValue))
            {
                continue;
            }

            DbFiltersContainer.Children.Add(BuildFilterRow(filter));
        }

        // Filtr, který už neexistuje (např. offline), nesmí zůstat zapnutý bez tlačítka pro vypnutí
        _activeFilters.RemoveWhere(id => !known.Contains(id));
    }

    // Stejný vzhled jako chipy ročníků v XAMLu
    private View BuildFilterRow(Filter filter)
    {
        var chip = new ChipButton
        {
            StyleId = filter.FilterValue,
            Text = filter.FilterName,
            IsSelected = _activeFilters.Contains(filter.FilterValue),
        };
        chip.Tapped += OnFilterClicked;
        return chip;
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
                    await HideSheetAsync();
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
            await ShowEventSheet(akce);
        }
    }

    // Detail akce v bottom sheetu (z pinu i ze seznamu)
    private async Task ShowEventSheet(AkceModel akce)
    {
        SheetTitle.Text = akce.Nazev;
        SheetDescription.Text = HtmlToPlainText(akce.Popis);
        SheetImage.Source = akce.ObrazekUrl;
        _currentWebUrl = akce.WebUrl;
        _eventLatitude = akce.Lat;
        _eventLongitude = akce.Lng;
        SheetDate.Text = akce.Datum.ToString("dddd d. MMMM", CsCulture);
        SheetTag.Text = RocnikTag(akce);
        SheetTagDot.Fill = new SolidColorBrush(Theme.Rocnik(akce.Rocnik));

        // --- LOGIKA STAVU AKCE V BOTTOM SHEETU ---
        var (statusText, kind) = GetEventStatus(akce);
        if (statusText == null)
        {
            SheetStatusBadge.IsVisible = false;
        }
        else
        {
            SheetStatusLabel.Text = statusText;
            switch (kind)
            {
                case EventStatusKind.Past:      // proběhlo: tlumený obrys
                    SheetStatusBadge.BackgroundColor = Colors.Transparent;
                    Theme.SetBrush(SheetStatusBadge, Border.StrokeProperty, "InkMuted");
                    SheetStatusBadge.StrokeThickness = 1.5;
                    Theme.Set(SheetStatusLabel, Label.TextColorProperty, "InkMuted");
                    break;
                case EventStatusKind.Live:      // právě probíhá: žlutá výplň
                    SheetStatusBadge.BackgroundColor = Theme.Fixed("Accent");
                    Theme.SetBrush(SheetStatusBadge, Border.StrokeProperty, "AccentEdge");
                    SheetStatusBadge.SetAppTheme<double>(Border.StrokeThicknessProperty, 1.5, 0);
                    SheetStatusLabel.TextColor = Theme.Fixed("OnAccent");
                    break;
                default:                        // dnes / zítra: obrys v barvě textu
                    SheetStatusBadge.BackgroundColor = Colors.Transparent;
                    Theme.SetBrush(SheetStatusBadge, Border.StrokeProperty, "Ink");
                    SheetStatusBadge.StrokeThickness = 1.5;
                    Theme.Set(SheetStatusLabel, Label.TextColorProperty, "Ink");
                    break;
            }
            SheetStatusBadge.IsVisible = true;
        }
        Sheet.IsVisible = true;
        // Animace vysunutí do náhledu: pevná výška náhledu (štítek, název, datum), aby byl název vidět
        // i na malých displejích, kde je oblast mapy pod hlavičkou nízká (dřív 0.818 × výška stránky)
        await Sheet.TranslateTo(0, Math.Max(0, SheetLayer.Height - SheetPeekHeight), 250, Easing.SpringOut);
    }

    private async Task HideSheetAsync()
    {
        await Sheet.TranslateTo(0, SheetLayer.Height, 200, Easing.CubicIn);
        Sheet.IsVisible = false;
    }

    private async void OnSheetCloseClicked(object? sender, EventArgs e) => await HideSheetAsync();

    private const double SheetPeekHeight = 176;

    private enum EventStatusKind { None, Past, Live, Soon }

    // Stav akce podle času (stejné prahy jako dřív: odhad trvání 1,5 h, dnes, zítra)
    private static (string? Text, EventStatusKind Kind) GetEventStatus(AkceModel akce)
    {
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
            return (AppResources.Events_StatusPast, EventStatusKind.Past);
        if (now >= eventStart && now <= assumedEnd)
            return (AppResources.Events_StatusLive, EventStatusKind.Live);
        if (eventStart.Date == now.Date)
        {
            var timeToStart = eventStart - now;
            return (timeToStart.TotalHours < 1
                ? string.Format(AppResources.Events_StatusInMinutesFormat, timeToStart.Minutes)
                : string.Format(AppResources.Events_StatusInHoursFormat, (int)timeToStart.TotalHours, timeToStart.Minutes), EventStatusKind.Soon);
        }
        if (eventStart.Date == now.Date.AddDays(1))
            return (AppResources.Events_StatusTomorrow, EventStatusKind.Soon);
        return (null, EventStatusKind.None);
    }

    // Aplikace je česká: data akcí vždy česky, i když má telefon jiný jazyk
    private static readonly System.Globalization.CultureInfo CsCulture = new("cs-CZ");

    private static string RocnikTag(AkceModel akce) =>
        int.TryParse(akce.Rocnik, out var r) && r > 0 ? string.Format(AppResources.Events_YearTagFormat, r) : AppResources.Tab_Events;

    // ── Seznam akcí (přepínač Mapa / Seznam) ─────────────────────────────────

    private List<AkceModel> _allEvents = new();

    private void RefreshEventsList()
    {
        var today = DateTime.Today;
        var items = _allEvents
            .Where(a => !string.IsNullOrEmpty(a.Identifikator) && _activeFilters.Contains(a.Identifikator))
            // nadcházející nahoře (od nejbližší), proběhlé pod nimi (od nejnovější)
            .OrderBy(a => a.Datum.ToLocalTime().Date < today ? 1 : 0)
            .ThenBy(a => a.Datum.ToLocalTime().Date < today ? -a.Datum.Ticks : a.Datum.Ticks)
            .Select(a =>
            {
                var (status, _) = GetEventStatus(a);
                return new EventListItem
                {
                    Akce = a,
                    Title = a.Nazev,
                    Tag = RocnikTag(a),
                    DotColor = new SolidColorBrush(Theme.Rocnik(a.Rocnik)),
                    DateText = a.Datum.ToString("dddd d. MMMM yyyy", CsCulture),
                    Status = status ?? string.Empty,
                };
            })
            .ToList();

        EventsList.ItemsSource = items;
        UpdateEventsEmptyState(items.Count);
        EventsCountLabel.Text = items.Count switch
        {
            1 => AppResources.Events_CountOne,
            >= 2 and <= 4 => string.Format(AppResources.Events_CountFewFormat, items.Count),
            _ => string.Format(AppResources.Events_CountManyFormat, items.Count),
        };
    }

    // Prázdný stav seznamu: odlišit nedostupný server od „žádné akce“ a od „nic pro tyto filtry“
    private void UpdateEventsEmptyState(int visibleCount)
    {
        bool empty = visibleCount == 0 && _eventsSource != EventsSource.NotLoaded;
        EventsEmptyHost.IsVisible = empty;
        if (!empty) return;

        if (_eventsSource == EventsSource.None)
        {
            EventsEmptyState.Title = AppResources.Events_LoadFailedTitle;
            EventsEmptyState.Text = AppResources.Events_LoadFailedText;
            EventsEmptyState.ButtonText = AppResources.Common_Retry;
        }
        else if (_allEvents.Count == 0)
        {
            EventsEmptyState.Title = AppResources.Events_NoneTitle;
            EventsEmptyState.Text = AppResources.Events_NoneText;
            EventsEmptyState.ButtonText = string.Empty;
        }
        else
        {
            EventsEmptyState.Title = AppResources.Events_FilterEmptyTitle;
            EventsEmptyState.Text = AppResources.Events_FilterEmptyText;
            EventsEmptyState.ButtonText = string.Empty;
        }
    }

    private async void OnEventsRetryClicked(object? sender, EventArgs e)
    {
        EventsEmptyState.ButtonText = string.Empty;   // žádné opakované ťukání během načítání
        try
        {
            await LoadEventsAsync(force: true);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Opakované načtení akcí selhalo: {ex.Message}");
        }
        UpdateEventsEmptyState(EventsList.ItemsSource is System.Collections.ICollection c ? c.Count : 0);
    }

    private void OnModeMapTapped(object sender, TappedEventArgs e) => SetListMode(false);
    private void OnModeListTapped(object sender, TappedEventArgs e) => SetListMode(true);

    private void SetListMode(bool list)
    {
        ModeMapButton.IsSelected = !list;
        ModeListButton.IsSelected = list;
        EventsListView.IsVisible = list;
        if (list) Sheet.IsVisible = false;
    }

    private async void OnEventListItemTapped(object sender, TappedEventArgs e)
    {
        if (sender is BindableObject b && b.BindingContext is EventListItem item)
        {
            SetListMode(false);
            CTUMap.MoveToRegion(MapSpan.FromCenterAndRadius(item.Akce.Pozice, Distance.FromKilometers(1)));
            await ShowEventSheet(item.Akce);
        }
    }

    private async void OnWebButtonClicked(object sender, EventArgs e)
    {
        if (!string.IsNullOrEmpty(_currentWebUrl)
            && Uri.TryCreate(_currentWebUrl, UriKind.Absolute, out var uri)
            && uri.Scheme == Uri.UriSchemeHttps)
        {
            // Otevøe systémový prohlížeè s danou adresou
            await Launcher.OpenAsync(uri);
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

    // Předkompilované regexy - metoda se volá pro každý pin/popis, nesmí rekompilovat vzor pokaždé
    private static readonly Regex ListItemOpenTagRegex = new(@"<li[^>]*>", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex LineBreakTagRegex = new(@"<(br|/p|p)[^>]*>", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex RemainingTagsRegex = new(@"<[^>]+>", RegexOptions.Compiled);

    // Převede HTML popisky akcí na čistý text pro UI prvky, které HTML nerenderují (např. SheetDescription)
    private static string HtmlToPlainText(string? html)
    {
        if (string.IsNullOrEmpty(html) || html.IndexOf('<') < 0)
        {
            // Žádné HTML tagy - vrátíme beze změny, ať se zbytečně nespouští regexy
            return html ?? string.Empty;
        }

        var text = ListItemOpenTagRegex.Replace(html, "\n• ");
        text = LineBreakTagRegex.Replace(text, "\n");
        text = RemainingTagsRegex.Replace(text, string.Empty);
        text = WebUtility.HtmlDecode(text);

        var lines = text
            .Split('\n')
            .Select(line => line.Trim())
            .Where(line => line.Length > 0);

        return string.Join(Environment.NewLine, lines);
    }
}