using CtuApp.Services;
using Plugin.Firebase.CloudMessaging;
using Plugin.Firebase.CloudMessaging.EventArgs;
using Plugin.LocalNotification;
using Plugin.LocalNotification.AndroidOption;

namespace CtuApp;

public class FirebaseService
{
    private readonly BookApiService _bookApiService;
    private static int _notificationId = 1000;

    public FirebaseService(BookApiService bookApiService)
    {
        _bookApiService = bookApiService;
        CrossFirebaseCloudMessaging.Current.NotificationReceived += OnNotificationReceived;

        CrossFirebaseCloudMessaging.Current.TokenChanged += OnTokenChanged;
    }

    private void OnNotificationReceived(object? sender, FCMNotificationReceivedEventArgs e)
    {
        var request = new NotificationRequest
        {
            NotificationId = System.Threading.Interlocked.Increment(ref _notificationId),
            Title = e.Notification?.Title ?? "CtuApp",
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
        if (!string.IsNullOrEmpty(e.Token))
        {
            System.Diagnostics.Debug.WriteLine("DEBUG: FCM TokenChanged, re-registering s backendem...");
            await _bookApiService.RegisterPushTokenAsync(e.Token);
        }
    }
    public async Task<bool> RegisterDeviceAsync()
    {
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