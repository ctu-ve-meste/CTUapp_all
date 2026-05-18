using Plugin.Firebase.CloudMessaging;
using Plugin.Firebase.CloudMessaging.EventArgs;
using Plugin.LocalNotification;
using Plugin.LocalNotification.AndroidOption;
using System.Net.Http.Headers;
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
                // Získání JWT tokenu z úložiště zařízení
                var jwtToken = Preferences.Get("DeviceJwtToken", string.Empty);

                if (string.IsNullOrEmpty(jwtToken))
                {
                    System.Diagnostics.Debug.WriteLine("DEBUG: FATAL ERROR - Chybí JWT token, nelze registrovat FCM token na backendu.");
                    return; // Backend by nás stejně vyrazil (401 Unauthorized)
                }

                using var client = new HttpClient();

                // Přidání JWT tokenu do hlavičky požadavku
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", jwtToken);

                // Můžeš smazat ten hardcodovaný klíč, pokud ho nepoužíváš jinde
                // client.DefaultRequestHeaders.Add("X-Api-Key", "Emission-Morally3-Sassy"); 

                var content = new StringContent(
                    $"\"{token}\"",
                    Encoding.UTF8,
                    "application/json");

#if DEBUG
                var url = "http://192.168.0.241:5000/api/Device/register";
#else
                var url = "https://cvm.vzdyonline.cz/api/Device/register";
#endif

                var response = await client.PostAsync(url, content);

                System.Diagnostics.Debug.WriteLine($"DEBUG: Server odpověděl: {response.StatusCode}");
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"DEBUG: FATAL ERROR: {ex.Message}");
        }
    }
}