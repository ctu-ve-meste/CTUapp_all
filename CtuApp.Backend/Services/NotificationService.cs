using FirebaseAdmin;
using FirebaseAdmin.Messaging;
using Google.Apis.Auth.OAuth2;
namespace CtuApp.Backend.Services;

public class NotificationService
{
    // Standardní proměnná Google SDK s cestou k JSON klíči service accountu.
    // V produkci ji nastavuje docker-compose na Docker secret /run/secrets/firebase_service_account.
    // Žádná jiná cesta (FIREBASE_SERVICE_ACCOUNT_JSON, service-account.json) se záměrně nepoužívá.
    private const string CredentialsEnvVar = "GOOGLE_APPLICATION_CREDENTIALS";

    public NotificationService(ILogger<NotificationService> logger)
    {
        if (FirebaseApp.DefaultInstance == null)
        {
            var app = FirebaseApp.Create(new AppOptions()
            {
                Credential = LoadCredential()
            });
            // Loguje se jen ID projektu, nikdy obsah klíče.
            logger.LogInformation("Firebase initialized via Application Default Credentials (project: {ProjectId}).",
                app.Options.ProjectId ?? "unknown");
        }
    }

    private static GoogleCredential LoadCredential()
    {
        var path = Environment.GetEnvironmentVariable(CredentialsEnvVar);

        if (string.IsNullOrWhiteSpace(path))
        {
            throw new InvalidOperationException(
                $"Firebase credentials are not configured: {CredentialsEnvVar} is not set. " +
                "In Docker it must point to the mounted secret (/run/secrets/firebase_service_account); " +
                "locally, to a service-account JSON file stored outside the repository.");
        }

        if (!File.Exists(path))
        {
            // Záměrně jen cesta, nikdy obsah souboru.
            throw new InvalidOperationException(
                $"{CredentialsEnvVar} points to '{path}', but the file does not exist or is not readable. " +
                "Check the Docker Compose secret source file and its permissions.");
        }

        // Application Default Credentials načte soubor z GOOGLE_APPLICATION_CREDENTIALS.
        return GoogleCredential.GetApplicationDefault();
    }

    /// <summary>
    /// Pošle push na zadané tokeny. Vrací tokeny, které Firebase označil jako neplatné (odinstalovaná appka,
    /// starý token) – volající je může smazat z DB.
    /// </summary>
    public async Task<List<string>> SendNotificationAsync(List<string> tokens, string title, string body)
    {
        var sentAt = DateTime.UtcNow;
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
                    DefaultVibrateTimings = true,
                    // Explicitní čas události: některé Androidy (Xiaomi) jinak ukázaly nesmyslný čas („2032R“).
                    EventTimestamp = sentAt
                }
            }
        }).ToList();

        var response = await FirebaseMessaging.DefaultInstance.SendEachAsync(messages);
        Console.WriteLine($"Úspěšně odesláno: {response.SuccessCount} zpráv.");

        var invalid = new List<string>();
        for (var i = 0; i < response.Responses.Count; i++)
        {
            var ex = response.Responses[i].Exception;
            if (ex?.MessagingErrorCode == MessagingErrorCode.Unregistered)
                invalid.Add(tokens[i]);
        }
        return invalid;
    }
}