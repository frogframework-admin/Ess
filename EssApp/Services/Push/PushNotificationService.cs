using System.Diagnostics;
#if ANDROID
using Android.Gms.Extensions;
using Firebase.Messaging;
#elif IOS
using UIKit;
using UserNotifications;
#endif

namespace EssApp.Services.Push;

public interface IPushNotificationService
{
    /// <summary>"android" / "ios" / lainnya.</summary>
    string PlatformName { get; }

    bool IsSupported { get; }

    /// <summary>Minta izin notifikasi lalu ambil token perangkat. null = tidak tersedia/ditolak.</summary>
    Task<string?> GetTokenAsync();

    /// <summary>Hapus badge ikon aplikasi & notifikasi di tray.</summary>
    void ClearBadge();
}

public class PushNotificationService : IPushNotificationService
{
#if ANDROID
    public string PlatformName => "android";
    public bool IsSupported => true;

    public async Task<string?> GetTokenAsync()
    {
        // Android 13+ wajib izin runtime POST_NOTIFICATIONS
        if (OperatingSystem.IsAndroidVersionAtLeast(33))
        {
            var status = await Permissions.RequestAsync<Permissions.PostNotifications>();
            if (status != PermissionStatus.Granted)
            {
                Debug.WriteLine("[Push] Izin notifikasi ditolak pengguna.");
                return null;
            }
        }

        try
        {
            // Gagal (IllegalStateException) bila google-services.json belum dipasang
            var token = await FirebaseMessaging.Instance.GetToken().AsAsync<Java.Lang.Object>();
            var value = token?.ToString();
            if (!string.IsNullOrEmpty(value)) PushNotificationHub.OnTokenRefreshed(value);
            return value;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[Push] Firebase belum dikonfigurasi / gagal ambil token: {ex.Message}");
            return null;
        }
    }

    public void ClearBadge() => AndroidNotificationHelper.CancelAll(Android.App.Application.Context);

#elif IOS
    public string PlatformName => "ios";
    public bool IsSupported => true;

    public async Task<string?> GetTokenAsync()
    {
        try
        {
            var result = await UNUserNotificationCenter.Current.RequestAuthorizationAsync(
                UNAuthorizationOptions.Alert | UNAuthorizationOptions.Badge | UNAuthorizationOptions.Sound);

            if (!result.Item1)
            {
                Debug.WriteLine("[Push] Izin notifikasi ditolak pengguna.");
                return null;
            }

            // Token dikirim iOS ke AppDelegate.RegisteredForRemoteNotifications
            var wait = PushNotificationHub.WaitForTokenAsync(TimeSpan.FromSeconds(15));
            await MainThread.InvokeOnMainThreadAsync(() =>
                UIApplication.SharedApplication.RegisterForRemoteNotifications());
            return await wait;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[Push] Gagal registrasi APNs: {ex.Message}");
            return null;
        }
    }

    public void ClearBadge() => MainThread.BeginInvokeOnMainThread(() =>
    {
        if (OperatingSystem.IsIOSVersionAtLeast(16))
            UNUserNotificationCenter.Current.SetBadgeCount(0, _ => { });
        else
            UIApplication.SharedApplication.ApplicationIconBadgeNumber = 0;
        UNUserNotificationCenter.Current.RemoveAllDeliveredNotifications();
    });

#else
    // Windows dll.: push belum diimplementasikan, notifikasi tetap tersedia di dalam aplikasi.
    public string PlatformName => DeviceInfo.Current.Platform.ToString().ToLowerInvariant();
    public bool IsSupported => false;
    public Task<string?> GetTokenAsync() => Task.FromResult<string?>(null);
    public void ClearBadge() { }
#endif
}
