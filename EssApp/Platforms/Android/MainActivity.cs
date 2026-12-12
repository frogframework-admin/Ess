using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using EssApp.Services;
using EssApp.Services.Push;

namespace EssApp;

[Activity(Theme = "@style/Maui.SplashTheme", MainLauncher = true, LaunchMode = LaunchMode.SingleTop,
    ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode |
                           ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density)]
public class MainActivity : MauiAppCompatActivity
{
    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        AndroidNotificationHelper.CreateChannel(this);
        HandleNotificationIntent(Intent);
    }

    protected override void OnNewIntent(Intent? intent)
    {
        base.OnNewIntent(intent);
        HandleNotificationIntent(intent);
    }

    protected override void OnActivityResult(int requestCode, Result resultCode, Intent? data)
    {
        base.OnActivityResult(requestCode, resultCode, data);
        PunchPhotoCapture.HandleActivityResult(requestCode, resultCode);
    }

    /// <summary>Aplikasi dibuka dari notifikasi → teruskan data "type"/"refId" ke router.</summary>
    private static void HandleNotificationIntent(Intent? intent)
    {
        var extras = intent?.Extras;
        if (extras is null || !extras.ContainsKey("type")) return;

        var data = new Dictionary<string, string>();
        foreach (var key in extras.KeySet() ?? new List<string>())
        {
            var value = extras.GetString(key);
            if (value is not null) data[key] = value;
        }

        // Cegah diproses ulang saat activity dibuat ulang
        intent!.RemoveExtra("type");

        PushNotificationHub.OnNotificationTapped(data);
    }
}
