using System.Diagnostics;
using Android.App;
using Android.Content;
using AndroidX.Core.App;

namespace EssApp;

public static class AndroidNotificationHelper
{
    /// <summary>Harus sama dengan meta-data default_notification_channel_id di AndroidManifest.xml.</summary>
    public const string ChannelId = "ess_default";

    public static void CreateChannel(Context context)
    {
        if (!OperatingSystem.IsAndroidVersionAtLeast(26)) return;

        var channel = new NotificationChannel(ChannelId, "ESS Notifications", NotificationImportance.High)
        {
            Description = "Leave, claim, approval, and announcement updates"
        };
        var manager = (NotificationManager?)context.GetSystemService(Context.NotificationService);
        manager?.CreateNotificationChannel(channel);
    }

    /// <summary>Tampilkan notifikasi lokal (dipakai saat pesan FCM diterima di foreground / data-only).</summary>
    public static void Show(Context context, string title, string body, IDictionary<string, string> data)
    {
        try
        {
            var intent = new Intent(context, typeof(MainActivity));
            intent.AddFlags(ActivityFlags.ClearTop | ActivityFlags.SingleTop);
            foreach (var (key, value) in data)
                intent.PutExtra(key, value);

            var requestCode = System.Environment.TickCount;
            var pendingIntent = PendingIntent.GetActivity(context, requestCode, intent,
                PendingIntentFlags.UpdateCurrent | PendingIntentFlags.Immutable);

            var notification = new NotificationCompat.Builder(context, ChannelId)
                .SetSmallIcon(Resource.Drawable.ic_stat_notify)
                .SetColor(Android.Graphics.Color.ParseColor("#1E40AF"))
                .SetContentTitle(title)
                .SetContentText(body)
                .SetStyle(new NotificationCompat.BigTextStyle().BigText(body))
                .SetPriority(NotificationCompat.PriorityHigh)
                .SetAutoCancel(true)
                .SetContentIntent(pendingIntent)
                .Build();

            NotificationManagerCompat.From(context).Notify(requestCode, notification);
        }
        catch (Exception ex)
        {
            // Mis. izin POST_NOTIFICATIONS belum diberikan
            Debug.WriteLine($"[Push] Gagal menampilkan notifikasi: {ex.Message}");
        }
    }

    public static void CancelAll(Context context) => NotificationManagerCompat.From(context).CancelAll();
}
