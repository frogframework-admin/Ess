using System.Text.Json.Serialization;

namespace EssApp.Models;

public class AttendanceRecord
{
    public DateTime Date { get; set; }
    public DateTime? ClockIn { get; set; }
    public DateTime? ClockOut { get; set; }
    public bool IsLate { get; set; }
    public string? Location { get; set; }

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

public record ClockRequest(double? Latitude, double? Longitude, DateTime Timestamp);
