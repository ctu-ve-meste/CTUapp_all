using CtuApp.Services;
using Plugin.Firebase.CloudMessaging;
using Plugin.Firebase.CloudMessaging.EventArgs;
using Plugin.LocalNotification;
using Plugin.LocalNotification.AndroidOption;
using CtuApp.Resources.Strings;

namespace CtuApp;

public class FirebaseService
{
    private readonly BookApiService _bookApiService;
    private static int _notificationId = 1000;

    /// <summary>
    /// true, pokud se podařilo inicializovat výchozí FirebaseApp. Bez google-services.json (např. build z CI
    /// bez secrets) je false: push nefunguje, ale aplikace kvůli tomu nepadá ani nečeká na token.
    /// </summary>
    public static bool IsAvailable { get; private set; }

#if ANDROID
    /// <summary>Bezpečná inicializace Firebase (volá se po souhlasu: při startu aktivity a z ConsentPage).</summary>
    public static bool TryInitialize(Android.Content.Context context)
    {
        try
        {
            if (Firebase.FirebaseApp.GetApps(context).Count > 0)
            {
                IsAvailable = true;
                return true;
            }

            // Bez konfigurace (google-services.json) vrací null – nic nevyhazuje, ale Firebase pak nelze používat
            IsAvailable = Firebase.FirebaseApp.InitializeApp(context) != null;
            if (!IsAvailable)
                System.Diagnostics.Debug.WriteLine("[FIREBASE] Chybí konfigurace (google-services.json) – push vypnuto.");
        }
        catch (Exception ex)
        {
            IsAvailable = false;
            System.Diagnostics.Debug.WriteLine($"[FIREBASE] Inicializace selhala: {ex.Message}");
        }
        return IsAvailable;
    }
#endif

    public FirebaseService(BookApiService bookApiService)
    {
        _bookApiService = bookApiService;
        try
        {
            CrossFirebaseCloudMessaging.Current.NotificationReceived += OnNotificationReceived;
            CrossFirebaseCloudMessaging.Current.TokenChanged += OnTokenChanged;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[FIREBASE] Nelze se přihlásit k událostem FCM: {ex.Message}");
        }
    }

    private void OnNotificationReceived(object? sender, FCMNotificationReceivedEventArgs e)
    {
        var request = new NotificationRequest
        {
            NotificationId = System.Threading.Interlocked.Increment(ref _notificationId),
            Title = e.Notification?.Title ?? AppResources.Notif_DefaultTitle,
            Description = e.Notification?.Body ?? string.Empty,

            Android = new AndroidOptions
            {
                ChannelId = "default_channel",
                Color = new AndroidColor("#000000"),
                IconSmallName = new AndroidIcon("notif_small_icon")
            }
        };

        LocalNotificationCenter.Current.Show(request);
    }

    private async void OnTokenChanged(object? sender, FCMTokenChangedEventArgs e)
    {
        if (string.IsNullOrEmpty(e.Token)) return;
        try
        {
            System.Diagnostics.Debug.WriteLine("DEBUG: FCM TokenChanged, re-registering s backendem...");
            await _bookApiService.RegisterPushTokenAsync(e.Token);
        }
        catch (Exception ex)
        {
            // async void: výjimka by jinak ukončila aplikaci
            System.Diagnostics.Debug.WriteLine($"[FIREBASE] Registrace nového tokenu selhala: {ex.Message}");
        }
    }
    public async Task<bool> RegisterDeviceAsync()
    {
#if ANDROID
        // Bez Firebase nemá smysl čekat na token (3 pokusy s prodlevou) – rovnou skončit
        if (!IsAvailable)
            return false;
#endif
        try
        {
            System.Diagnostics.Debug.WriteLine("DEBUG: Startuji registraci Firebase...");
            await CrossFirebaseCloudMessaging.Current.CheckIfValidAsync();

            string? token = null;
            for (int attempt = 1; attempt <= 3 && string.IsNullOrEmpty(token); attempt++)
            {
                try
                {
                    token = await CrossFirebaseCloudMessaging.Current.GetTokenAsync();
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"DEBUG: GetTokenAsync pokus {attempt} selhal: {ex.Message}");
                }

                if (string.IsNullOrEmpty(token) && attempt < 3)
                    await Task.Delay(TimeSpan.FromSeconds(attempt * 2));
            }

            System.Diagnostics.Debug.WriteLine($"DEBUG: Získaný token: {token}");

            if (string.IsNullOrEmpty(token))
            {
                System.Diagnostics.Debug.WriteLine("DEBUG: FCM token nedostupný ani po opakovaných pokusech.");
                return false;
            }
            bool success = await _bookApiService.RegisterPushTokenAsync(token);
            System.Diagnostics.Debug.WriteLine($"DEBUG: Registrace FCM tokenu na backendu: {(success ? "OK" : "SELHALA")}");
            return success;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"DEBUG: FATAL ERROR: {ex.Message}");
            return false;
        }
    }
}