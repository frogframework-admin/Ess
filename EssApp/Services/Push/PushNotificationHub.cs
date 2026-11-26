using System.Diagnostics;
using EssApp.Models;

namespace EssApp.Services.Push;

/// <summary>Isi notifikasi push yang relevan untuk aplikasi.</summary>
public sealed record PushPayload(string Type, string? RefId, string? Title, string? Body)
{
    public static PushPayload FromData(IDictionary<string, string> data)
    {
        string? Get(string key) => data.TryGetValue(key, out var v) && !string.IsNullOrEmpty(v) ? v : null;

        return new PushPayload(
            Get("type") ?? NotificationTypes.General,
            Get("refId") ?? Get("ref_id"),
            Get("title"),
            Get("body"));
    }
}

/// <summary>
/// Jembatan statis antara kode native (FirebaseMessagingService / AppDelegate)
/// dan kode aplikasi. Kode native memanggil On*; aplikasi berlangganan event-nya.
/// </summary>
public static class PushNotificationHub
{
    private static TaskCompletionSource<string?>? _tokenTcs;
    private static PushPayload? _pendingTap;

    /// <summary>Token FCM (Android) / APNs (iOS) terakhir yang diketahui.</summary>
    public static string? LastToken { get; private set; }

    public static event Action<string>? TokenRefreshed;
    public static event Action<PushPayload>? NotificationReceived;
    public static event Action<PushPayload>? NotificationTapped;

    // ---------- Dipanggil dari kode native ----------
    public static void OnTokenRefreshed(string token)
    {
        Debug.WriteLine($"[Push] Token: {token}");
        LastToken = token;
        _tokenTcs?.TrySetResult(token);
        TokenRefreshed?.Invoke(token);
    }

    public static void OnRegistrationFailed(string error)
    {
        Debug.WriteLine($"[Push] Registrasi gagal: {error}");
        _tokenTcs?.TrySetResult(null);
    }

    /// <summary>Notifikasi diterima saat aplikasi terbuka (foreground).</summary>
    public static void OnNotificationReceived(IDictionary<string, string> data) =>
        NotificationReceived?.Invoke(PushPayload.FromData(data));

    /// <summary>Pengguna mengetuk notifikasi. Disimpan bila aplikasi belum siap (cold start).</summary>
    public static void OnNotificationTapped(IDictionary<string, string> data)
    {
        var payload = PushPayload.FromData(data);
        if (NotificationTapped is null)
            _pendingTap = payload;
        else
            NotificationTapped.Invoke(payload);
    }

    // ---------- Dipakai aplikasi ----------
    public static PushPayload? TakePendingTap()
    {
        var p = _pendingTap;
        _pendingTap = null;
        return p;
    }

    internal static async Task<string?> WaitForTokenAsync(TimeSpan timeout)
    {
        var tcs = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        _tokenTcs = tcs;
        var finished = await Task.WhenAny(tcs.Task, Task.Delay(timeout));
        _tokenTcs = null;
        return finished == tcs.Task ? tcs.Task.Result : LastToken;
    }
}
