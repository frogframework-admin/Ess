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
    public string? DocType { get; set; }
    public string? DocName { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public bool IsRead { get; set; }
    public bool ActionRequired { get; set; }
    public bool IsArchived { get; set; }
    public string SenderName { get; set; } = string.Empty;
    public string SenderInitials { get; set; } = string.Empty;
    public string? SenderPhotoUrl { get; set; }

    [JsonIgnore] public bool IsUnread => !IsRead;

    [JsonIgnore]
    // Glyph Material Symbols; tampilkan dengan Style="{StaticResource IconLabel}"
    public string Icon => Type switch
    {
        NotificationTypes.LeaveDecided => Controls.Icons.Event,
        NotificationTypes.LeaveToApprove => Controls.Icons.EditNote,
        NotificationTypes.ClaimDecided => Controls.Icons.Payments,
        NotificationTypes.ClaimToApprove => Controls.Icons.ReceiptLong,
        NotificationTypes.Announcement => Controls.Icons.Campaign,
        _ => Controls.Icons.Notifications
    };

    [JsonIgnore]
    public string TimeAgoText
    {
        get
        {
            var span = DateTime.Now - CreatedAt;
            if (span.TotalMinutes < 1) return "Just now";
            if (span.TotalMinutes < 60) return $"{(int)span.TotalMinutes}m ago";
            if (span.TotalHours < 24) return $"{(int)span.TotalHours}h ago";
            if (span.TotalDays < 7) return $"{(int)span.TotalDays}d ago";
            return CreatedAt.ToString("dd MMM yyyy");
        }
    }
}

/// <summary>Token perangkat yang didaftarkan ke server untuk menerima push.</summary>
public record DeviceRegistration(string Token, string Platform, string AppVersion, string DeviceModel);

public record UnreadCountResponse(int Count);
