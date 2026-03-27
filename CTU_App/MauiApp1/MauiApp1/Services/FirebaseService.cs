using Plugin.Firebase.CloudMessaging;
using Plugin.Firebase.CloudMessaging.EventArgs;
using Plugin.LocalNotification;
using Plugin.LocalNotification.AndroidOption;
using System.Text;
public class FirebaseService
{
    public FirebaseService()
    {
        // Subscribe to incoming FCM messages (handles FOREGROUND notifications)
        CrossFirebaseCloudMessaging.Current.NotificationReceived += OnNotificationReceived;
    }
    private void OnNotificationReceived(object? sender, FCMNotificationReceivedEventArgs e)
    {
        var request = new NotificationRequest
        {
            NotificationId = new Random().Next(1000, 9999),
            Title = e.Notification?.Title ?? "CtuApp",
            Description = e.Notification?.Body ?? "",
            Android = new AndroidOptions
            {
                ChannelId = "default_channel",
                IconSmallName = new AndroidIcon("notif_icon")
            }
        };
        LocalNotificationCenter.Current.Show(request);
    }
    public async Task RegisterDeviceAsync()
    {
        try
        {
            System.Diagnostics.Debug.WriteLine("DEBUG: Startuji registraci Firebase...");
            await CrossFirebaseCloudMessaging.Current.CheckIfValidAsync();
            var token = await CrossFirebaseCloudMessaging.Current.GetTokenAsync();
            System.Diagnostics.Debug.WriteLine($"DEBUG: Získaný token: {token}");

            if (!string.IsNullOrEmpty(token))
            {
                using var client = new HttpClient();
                client.DefaultRequestHeaders.Add("X-Api-Key", "Emission-Morally3-Sassy");
                var content = new StringContent($"\"{token}\"", Encoding.UTF8, "application/json");
                var response = await client.PostAsync("https://cvm.vzdyonline.cz/api/Device/register", content);
                System.Diagnostics.Debug.WriteLine($"DEBUG: Server odpověděl: {response.StatusCode}");
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"DEBUG: FATAL ERROR: {ex.Message}");
        }
    }
}