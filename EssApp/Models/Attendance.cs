using System.Text.Json.Serialization;

namespace EssApp.Models;

public class AttendanceRecord
{
    public DateTime Date { get; set; }
    public DateTime? ClockIn { get; set; }
    public DateTime? ClockOut { get; set; }
    public bool IsLate { get; set; }
    public bool IsLateOut { get; set; }
    public string? DayType { get; set; }
    public string? DayLabel { get; set; }
    public string? ShiftName { get; set; }
    public string? ShiftStart { get; set; }
    public string? ShiftEnd { get; set; }
    public string? Location { get; set; }
    public List<AttendancePunchLog> Punches { get; set; } = [];

    /// <summary>Peringatan setelah absen berhasil (mis. foto gagal diunggah); tidak ikut disimpan.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public string? Warning { get; set; }

    [JsonIgnore] public string DayText => Date.ToString("ddd, dd MMM");
    [JsonIgnore] public string ClockInText => ClockIn?.ToString("HH:mm") ?? "--:--";
    [JsonIgnore] public string ClockOutText => ClockOut?.ToString("HH:mm") ?? "--:--";

    [JsonIgnore] public bool IsLateOrLateOut => IsLate || IsLateOut;
    [JsonIgnore] public bool IsNotClockedIn => ClockIn is null && !IsLateOrLateOut;
    [JsonIgnore] public bool HasShift => !string.IsNullOrWhiteSpace(ShiftName);

    [JsonIgnore]
    public string ShiftText => !HasShift ? string.Empty
        : !string.IsNullOrWhiteSpace(ShiftStart) && !string.IsNullOrWhiteSpace(ShiftEnd)
            ? $"{ShiftName} ({ShiftStart}–{ShiftEnd})"
            : ShiftName!;

    [JsonIgnore]
    public string StatusText
    {
        get
        {
            if (IsLate && IsLateOut) return "Late-In, Late-Out";
            if (IsLate) return "Late-In";
            if (IsLateOut) return "Late-Out";
            if (ClockIn is not null) return "On time";
            if (!string.IsNullOrWhiteSpace(DayType))
                return string.IsNullOrWhiteSpace(DayLabel) ? DayType : $"{DayType} • {DayLabel}";
            return "Not clocked in";
        }
    }

    [JsonIgnore]
    public string WorkingHoursText
    {
        get
        {
            if (ClockIn is null || ClockOut is null) return "-";
            var span = ClockOut.Value - ClockIn.Value;
            return $"{(int)span.TotalHours}h {span.Minutes}m";
        }
    }
}

/// <param name="Accuracy">Akurasi GPS dalam meter dari perangkat (null bila tidak diketahui).</param>
/// <param name="Photo">Foto bukti absen (JPEG ≤ 1 MB) yang diunggah setelah absen tercatat; null bila tidak ada.</param>
/// <param name="IsDeviceCompromised">Tebakan ponsel di-root/jailbreak (lihat <c>DeviceIntegrity</c>); sinyal, bukan bukti.</param>
/// <param name="IsMockLocation">True bila sistem menandai lokasi berasal dari penyedia lokasi palsu (aplikasi GPS palsu).</param>
/// <param name="Face">Hasil pencocokan wajah di perangkat (null bila HR tidak mewajibkan wajah).</param>
public record ClockRequest(double? Latitude, double? Longitude, DateTime Timestamp,
                           double? Accuracy = null, bool IsMockLocation = false, bool IsDeviceCompromised = false,
                           ReceiptFile? Photo = null, FaceMatch? Face = null);

public class AttendancePunchLog
{
    public string Type { get; set; } = "in";
    public string Status { get; set; } = "accepted";
    public DateTime Time { get; set; }
    public string? Location { get; set; }
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public double? AccuracyMeters { get; set; }
    public double? DistanceMeters { get; set; }
    public bool IsOffline { get; set; }
    public bool HasPhoto { get; set; }
    public string? PhotoUrl { get; set; }

    [JsonIgnore] public bool IsClockIn => string.Equals(Type, "in", StringComparison.OrdinalIgnoreCase);
    [JsonIgnore] public string TypeLabel => IsClockIn ? "Clock In" : "Clock Out";
    [JsonIgnore] public string TimeText => Time.ToString("HH:mm:ss");
    [JsonIgnore] public string ShortTimeText => Time.ToString("HH:mm");
    [JsonIgnore] public bool HasCoordinates => Latitude.HasValue && Longitude.HasValue;

    [JsonIgnore]
    public string StatusLabel => Status.ToLowerInvariant() switch
    {
        "accepted" => "Accepted",
        "flagged" => "Flagged",
        "rejected" => "Rejected",
        _ => Status
    };

    [JsonIgnore]
    public string AccuracyText => AccuracyMeters is { } acc
        ? $"Location accuracy {Math.Round(acc):0} meters"
        : HasCoordinates ? "Location recorded" : "Location not recorded";

    [JsonIgnore]
    public string MetaText
    {
        get
        {
            var parts = new List<string>();
            if (!string.IsNullOrWhiteSpace(Location)) parts.Add(Location);
            if (DistanceMeters is { } dist) parts.Add($"{Math.Round(dist):0} m");
            if (IsOffline) parts.Add("Offline");
            return parts.Count > 0 ? string.Join(" • ", parts) : StatusLabel;
        }
    }
}
