using EssApp.Services.Push;
using Foundation;
using UIKit;
using UserNotifications;

namespace EssApp;

[Register("AppDelegate")]
public class AppDelegate : MauiUIApplicationDelegate
{
    // Referensi kuat agar delegate tidak di-GC
    private static readonly NotificationCenterDelegate NotificationDelegate = new();

    protected override MauiApp CreateMauiApp() => MauiProgram.CreateMauiApp();

    public override bool FinishedLaunching(UIApplication application, NSDictionary? launchOptions)
    {
        // Harus dipasang sebelum FinishedLaunching selesai agar tap saat cold start tertangkap
        UNUserNotificationCenter.Current.Delegate = NotificationDelegate;
        return base.FinishedLaunching(application, launchOptions!);
    }

    // Optional iOS UIApplicationDelegate protocol methods exported via ObjC selector.
    [Export("application:didRegisterForRemoteNotificationsWithDeviceToken:")]
    public void RegisteredForRemoteNotifications(UIApplication application, NSData deviceToken)
    {
        var token = Convert.ToHexString(deviceToken.ToArray()).ToLowerInvariant();
        PushNotificationHub.OnTokenRefreshed(token);
    }

    [Export("application:didFailToRegisterForRemoteNotificationsWithError:")]
    public void FailedToRegisterForRemoteNotifications(UIApplication application, NSError error) =>
        PushNotificationHub.OnRegistrationFailed(error.LocalizedDescription);
}

/// <summary>Menangani notifikasi saat foreground dan saat notifikasi diketuk.</summary>
public class NotificationCenterDelegate : UNUserNotificationCenterDelegate
{
    public override void WillPresentNotification(UNUserNotificationCenter center, UNNotification notification,
        Action<UNNotificationPresentationOptions> completionHandler)
    {
        PushNotificationHub.OnNotificationReceived(ToDictionary(notification.Request.Content));

        // Tetap tampilkan banner walau aplikasi sedang dibuka
        completionHandler(UNNotificationPresentationOptions.Banner |
                          UNNotificationPresentationOptions.List |
                          UNNotificationPresentationOptions.Sound |
                          UNNotificationPresentationOptions.Badge);
    }

    public override void DidReceiveNotificationResponse(UNUserNotificationCenter center,
        UNNotificationResponse response, Action completionHandler)
    {
        if (response.IsDefaultAction)
            PushNotificationHub.OnNotificationTapped(ToDictionary(response.Notification.Request.Content));
        completionHandler();
    }

    /// <summary>Ambil key kustom (type, refId, ...) dari payload APNs, abaikan blok "aps".</summary>
    private static Dictionary<string, string> ToDictionary(UNNotificationContent content)
    {
        var data = new Dictionary<string, string>();
        foreach (var key in content.UserInfo.Keys)
        {
            var name = key.ToString();
            if (name == "aps") continue;
            data[name] = content.UserInfo[key]?.ToString() ?? string.Empty;
        }
        data["title"] = content.Title;
        data["body"] = content.Body;
        return data;
    }
}
