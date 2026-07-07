using CtuApp;
using Plugin.Firebase.CloudMessaging;
using Plugin.Firebase.CloudMessaging.EventArgs;
using Plugin.LocalNotification;
using Plugin.LocalNotification.AndroidOption;
using System.Net.Http.Headers;
using System.Text;
public class FirebaseService
{
    private readonly HttpClient _httpClient;
    private const string BaseUrl = MauiProgram.ApiBaseUrl;
    private static int _notificationId = 1000;

    public FirebaseService(HttpClient httpClient)
    {
        _httpClient = httpClient;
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
                IconSmallName = new AndroidIcon("notif_small_icon")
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

                // Přidání JWT tokenu do hlavičky požadavku (na factory-backed klientovi)
                _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", jwtToken);

                var content = new StringContent(
                    $"\"{token}\"",
                    Encoding.UTF8,
                    "application/json");

                var url = $"{BaseUrl}/Device/register";

                var response = await _httpClient.PostAsync(url, content);

                System.Diagnostics.Debug.WriteLine($"DEBUG: Server odpověděl: {response.StatusCode}");
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"DEBUG: FATAL ERROR: {ex.Message}");
        }
    }
}