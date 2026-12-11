using System.Text.Json.Serialization;

namespace EssApp.Models;

public class AttendanceRecord
{
    public DateTime Date { get; set; }
    public DateTime? ClockIn { get; set; }
    public DateTime? ClockOut { get; set; }
    public bool IsLate { get; set; }
    public string? Location { get; set; }

    /// <summary>Peringatan setelah absen berhasil (mis. foto gagal diunggah); tidak ikut disimpan.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public string? Warning { get; set; }

    [JsonIgnore] public string DayText => Date.ToString("ddd, dd MMM");
    [JsonIgnore] public string ClockInText => ClockIn?.ToString("HH:mm") ?? "--:--";
    [JsonIgnore] public string ClockOutText => ClockOut?.ToString("HH:mm") ?? "--:--";

    [JsonIgnore]
    public string StatusText => ClockIn is null ? "Belum absen"
        : IsLate ? "Terlambat"
        : "Tepat waktu";

    [JsonIgnore]
    public string WorkingHoursText
    {
        get
        {
            if (ClockIn is null || ClockOut is null) return "-";
            var span = ClockOut.Value - ClockIn.Value;
            return $"{(int)span.TotalHours}j {span.Minutes}m";
        }
    }
}

/// <param name="Accuracy">Akurasi GPS dalam meter dari perangkat (null bila tidak diketahui).</param>
/// <param name="Photo">Foto bukti absen (JPEG ≤ 1 MB) yang diunggah setelah absen tercatat; null bila tidak ada.</param>
/// <param name="IsDeviceCompromised">Tebakan ponsel di-root/jailbreak (lihat <c>DeviceIntegrity</c>); sinyal, bukan bukti.</param>
/// <param name="IsMockLocation">True bila sistem menandai lokasi berasal dari penyedia lokasi palsu (aplikasi GPS palsu).</param>
public record ClockRequest(double? Latitude, double? Longitude, DateTime Timestamp,
                           double? Accuracy = null, bool IsMockLocation = false, bool IsDeviceCompromised = false,
                           ReceiptFile? Photo = null);
