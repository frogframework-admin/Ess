using System.Text.Json.Serialization;

namespace EssApp.Models;

/// <summary>
/// Nilai field "type" pada payload push & notifikasi in-app.
/// Server harus memakai string yang sama.
/// </summary>
public static class NotificationTypes
{
    public const string LeaveDecided = "leave_status";      // cuti saya disetujui/ditolak   → refId = leaveId
    public const string LeaveToApprove = "leave_approval";  // ada cuti tim menunggu (atasan) → refId = leaveId
    public const string ClaimDecided = "claim_status";      // klaim saya diproses/dibayar   → refId = claimId
    public const string ClaimToApprove = "claim_approval";  // ada klaim tim menunggu (atasan) → refId = claimId
    public const string Announcement = "announcement";      // pengumuman baru              → refId = announcementId
    public const string General = "general";
}

public class AppNotification
{
    public int Id { get; set; }
    public string Type { get; set; } = NotificationTypes.General;
    public string? RefId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public bool IsRead { get; set; }

    [JsonIgnore] public bool IsUnread => !IsRead;

    [JsonIgnore]
    public string Icon => Type switch
    {
        NotificationTypes.LeaveDecided => "📅",
        NotificationTypes.LeaveToApprove => "📝",
        NotificationTypes.ClaimDecided => "💰",
        NotificationTypes.ClaimToApprove => "🧾",
        NotificationTypes.Announcement => "📢",
        _ => "🔔"
    };

    [JsonIgnore]
    public string TimeAgoText
    {
        get
        {
            var span = DateTime.Now - CreatedAt;
            if (span.TotalMinutes < 1) return "Baru saja";
            if (span.TotalMinutes < 60) return $"{(int)span.TotalMinutes} menit lalu";
            if (span.TotalHours < 24) return $"{(int)span.TotalHours} jam lalu";
            if (span.TotalDays < 7) return $"{(int)span.TotalDays} hari lalu";
            return CreatedAt.ToString("dd MMM yyyy");
        }
    }
}

/// <summary>Token perangkat yang didaftarkan ke server untuk menerima push.</summary>
public record DeviceRegistration(string Token, string Platform, string AppVersion, string DeviceModel);

public record UnreadCountResponse(int Count);
