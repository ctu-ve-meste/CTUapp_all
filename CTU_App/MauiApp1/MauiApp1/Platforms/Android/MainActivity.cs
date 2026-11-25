using Android.App;
using Android.Content.PM;
using Android.OS;

namespace CtuApp
{
    [Activity(Theme = "@style/MainTheme", MainLauncher = true, LaunchMode = LaunchMode.SingleTop,
        ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation |
        ConfigChanges.UiMode | ConfigChanges.ScreenLayout |
        ConfigChanges.SmallestScreenSize | ConfigChanges.Density)]
    public class MainActivity : MauiAppCompatActivity
    {
        protected override void OnCreate(Bundle? savedInstanceState)
        {
            base.OnCreate(savedInstanceState);
            CreateNotificationChannel(); // ✅ Just call it once, here
            // Barva systémových lišt hned od startu (dřív až po návštěvě Nastavení)
            CtuApp.Platforms.Android.StatusBarHelper.ApplyTheme(Microsoft.Maui.Controls.Application.Current?.RequestedTheme ?? Microsoft.Maui.ApplicationModel.AppTheme.Unspecified);
        }

        private void CreateNotificationChannel()
        {
            if (Build.VERSION.SdkInt >= BuildVersionCodes.O)
            {
                var channel = new NotificationChannel(
                    "default_channel",
                    CtuApp.Resources.Strings.AppResources.Notif_ChannelName,
                    NotificationImportance.High
                )
                {
                    Description = CtuApp.Resources.Strings.AppResources.Notif_ChannelDescription
                };
                var manager = GetSystemService(NotificationService) as NotificationManager;
                manager?.CreateNotificationChannel(channel);
            }
        }
    }
}