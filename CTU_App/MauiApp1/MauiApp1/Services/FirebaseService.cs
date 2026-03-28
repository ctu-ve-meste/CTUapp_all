using Plugin.Firebase.CloudMessaging;
using Plugin.Firebase.CloudMessaging.EventArgs;
using Plugin.LocalNotification;
using Plugin.LocalNotification.AndroidOption;
using System.Text;

public class FirebaseService
{
    private static int _notificationId = 1000;

    public FirebaseService()
    {
        CrossFirebaseCloudMessaging.Current.NotificationReceived += OnNotificationReceived;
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
                IconSmallName = new AndroidIcon("notif_small_icon"),
                IconLargeName = new AndroidIcon("notif_large_icon"),
                Color = new AndroidColor("#000000"),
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
                var content = new StringContent(
                    $"\"{token}\"",
                    Encoding.UTF8,
                    "application/json");

                var response = await client.PostAsync(
                    "https://cvm.vzdyonline.cz/api/Device/register",
                    content);

                System.Diagnostics.Debug.WriteLine(
                    $"DEBUG: Server odpověděl: {response.StatusCode}");
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"DEBUG: FATAL ERROR: {ex.Message}");
        }
    }
}