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
