using System.Diagnostics;
using EssApp.Models;

namespace EssApp.Services.Push;

/// <summary>
/// Menerjemahkan notifikasi (push yang diketuk atau item di pusat notifikasi)
/// menjadi navigasi ke halaman terkait.
/// </summary>
public class NotificationRouter
{
    private readonly SessionStore _session;
    private PushPayload? _pending;

    /// <summary>Dipicu saat ada notifikasi baru / status baca berubah (untuk badge).</summary>
    public event Action? NotificationsChanged;

    public NotificationRouter(SessionStore session)
    {
        _session = session;

        PushNotificationHub.NotificationTapped += OnTapped;
        PushNotificationHub.NotificationReceived += _ =>
            MainThread.BeginInvokeOnMainThread(() => NotificationsChanged?.Invoke());

        // Notifikasi diketuk sebelum router dibuat (cold start)
        _pending = PushNotificationHub.TakePendingTap();
    }

    private void OnTapped(PushPayload payload)
    {
        if (_session.IsAuthenticated && Shell.Current is not null)
            MainThread.BeginInvokeOnMainThread(async () => await NavigateAsync(payload.Type, payload.RefId));
        else
            _pending = payload; // diproses setelah login / restore sesi
    }

    /// <summary>Panggil setelah pengguna masuk ke Beranda.</summary>
    public async Task ProcessPendingAsync()
    {
        if (_pending is null) return;
        var p = _pending;
        _pending = null;
        await NavigateAsync(p.Type, p.RefId);
    }

    public void RaiseChanged() => NotificationsChanged?.Invoke();

    public static async Task NavigateAsync(string type, string? refId)
    {
        const string home = AppShell.Routes.Dashboard;
        int.TryParse(refId, out var id);

        try
        {
            switch (type)
            {
                case NotificationTypes.LeaveDecided:
                    await Shell.Current.GoToAsync(AppShell.Routes.Leave);
                    break;

                case NotificationTypes.ClaimDecided when id > 0:
                    await Shell.Current.GoToAsync($"{home}/{AppShell.Routes.Claims}/{AppShell.Routes.ClaimDetail}",
                        new Dictionary<string, object> { ["Id"] = id });
                    break;

                case NotificationTypes.LeaveToApprove when id > 0:
                    await Shell.Current.GoToAsync($"{home}/{AppShell.Routes.Approvals}/{AppShell.Routes.ApprovalDetail}",
                        new Dictionary<string, object> { ["Id"] = id, ["Category"] = "leave" });
                    break;

                case NotificationTypes.ClaimToApprove when id > 0:
                    await Shell.Current.GoToAsync($"{home}/{AppShell.Routes.Approvals}/{AppShell.Routes.ClaimDetail}",
                        new Dictionary<string, object> { ["Id"] = id, ["Category"] = "claim" });
                    break;

                case NotificationTypes.Announcement:
                    await Shell.Current.GoToAsync(home);
                    break;

                default:
                    await Shell.Current.GoToAsync($"{home}/{AppShell.Routes.Notifications}");
                    break;
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[Push] Navigasi gagal ({type}/{refId}): {ex.Message}");
        }
    }
}
