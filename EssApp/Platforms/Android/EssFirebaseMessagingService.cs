using Android.App;
using EssApp.Services.Push;
using Firebase.Messaging;

namespace EssApp;

/// <summary>
/// Menerima pesan FCM.
/// - Pesan "data-only" selalu masuk ke OnMessageReceived (foreground & background) → kita tampilkan sendiri.
/// - Pesan dengan blok "notification" saat aplikasi di background ditampilkan otomatis oleh sistem;
///   saat diketuk, field "data" ikut sebagai Intent extras ke MainActivity.
/// </summary>
[Service(Exported = false)]
[IntentFilter(new[] { "com.google.firebase.MESSAGING_EVENT" })]
public class EssFirebaseMessagingService : FirebaseMessagingService
{
    public override void OnNewToken(string token)
    {
        base.OnNewToken(token);
        PushNotificationHub.OnTokenRefreshed(token);
    }

    public override void OnMessageReceived(RemoteMessage message)
    {
        base.OnMessageReceived(message);

        var data = message.Data is null
            ? new Dictionary<string, string>()
            : new Dictionary<string, string>(message.Data);

        var notification = message.GetNotification();
        var title = notification?.Title ?? (data.TryGetValue("title", out var t) ? t : "ESS Mobile");
        var body = notification?.Body ?? (data.TryGetValue("body", out var b) ? b : string.Empty);
        data["title"] = title;
        data["body"] = body;

        AndroidNotificationHelper.Show(this, title, body, data);
        PushNotificationHub.OnNotificationReceived(data);
    }
}
