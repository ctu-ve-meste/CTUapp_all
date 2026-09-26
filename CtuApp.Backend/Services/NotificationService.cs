using FirebaseAdmin;
using FirebaseAdmin.Messaging;
using Google.Apis.Auth.OAuth2;
namespace CtuApp.Backend.Services;

public class NotificationService
{
    public NotificationService()
    {
        if (FirebaseApp.DefaultInstance == null)
        {
            FirebaseApp.Create(new AppOptions()
            {
                Credential = LoadCredential()
            });
        }
    }

    private static GoogleCredential LoadCredential()
    {
        // Preferovaná cesta: JSON klíč z proměnné prostředí / secret manageru (nikdy commitovaný do repa).
        var credentialJson = Environment.GetEnvironmentVariable("FIREBASE_SERVICE_ACCOUNT_JSON");
        if (!string.IsNullOrWhiteSpace(credentialJson))
        {
            return GoogleCredential.FromJson(credentialJson);
        }

        // Záložní cesta pro lokální vývoj: soubor mimo git (viz .gitignore), např. mountnutý do kontejneru.
        if (File.Exists("service-account.json"))
        {
            return GoogleCredential.FromFile("service-account.json");
        }

        throw new InvalidOperationException(
            "Chybí Firebase service account credentials. Nastav proměnnou prostředí FIREBASE_SERVICE_ACCOUNT_JSON " +
            "(obsah JSON klíče) nebo poskytni lokální service-account.json (nikdy jej necommituj do gitu).");
    }

    public async Task SendNotificationAsync(List<string> tokens, string title, string body)
    {
        var messages = tokens.Select(token => new Message()
        {
            Token = token,
            Notification = new Notification()
            {
                Title = title,
                Body = body
            },

            Data = new Dictionary<string, string>(),
            Android = new AndroidConfig()
            {
                Priority = Priority.Normal,
                Notification = new AndroidNotification()
                {
                    ClickAction = "TOP_ACTION_CLICK",
                    DefaultSound = true,
                    DefaultVibrateTimings = true
                }
            }
        }).ToList();

        var response = await FirebaseMessaging.DefaultInstance.SendEachAsync(messages);
        Console.WriteLine($"Úspěšně odesláno: {response.SuccessCount} zpráv.");
    }
}