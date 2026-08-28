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
                // Cesta k tvému tajnému JSON klíči z Firebase Console
                Credential = GoogleCredential.FromFile("service-account.json")
            });
        }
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