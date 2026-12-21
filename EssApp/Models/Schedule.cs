using System.Text.Json.Serialization;

namespace EssApp.Models;

public enum ScheduleKind { Work, Rest, Leave, Holiday }

/// <summary>Satu hari pada jadwal kerja karyawan.</summary>
public class ScheduleDay
{
    public DateTime Date { get; set; }
    public ScheduleKind Kind { get; set; }
    public string? ShiftType { get; set; }
    public DateTime? Start { get; set; }
    public DateTime? End { get; set; }
    public string? DayCategory { get; set; }
    public bool IsPublicHoliday { get; set; }

    [JsonIgnore] public bool IsToday => Date.Date == DateTime.Today;
    [JsonIgnore] public string DayText => Date.ToString("ddd, dd MMM");

    [JsonIgnore]
    public string Title => Kind switch
    {
        ScheduleKind.Work => string.IsNullOrWhiteSpace(ShiftType) ? "Work" : ShiftType!,
        ScheduleKind.Rest => "Weekly rest day",
        ScheduleKind.Leave => "Leave",
        _ => "Public holiday"
    };

    [JsonIgnore]
    public string TimeText => Kind == ScheduleKind.Work && Start is { } s && End is { } e
        ? $"{s:HH:mm} – {e:HH:mm}{(e.Date > s.Date ? " (+1 day)" : string.Empty)}"
        : (IsPublicHoliday && Kind != ScheduleKind.Holiday ? "Public holiday" : string.Empty);

    [JsonIgnore] public bool HasTime => !string.IsNullOrEmpty(TimeText);
    [JsonIgnore] public bool IsWork => Kind == ScheduleKind.Work;
    [JsonIgnore] public bool IsOffOrHoliday => Kind == ScheduleKind.Rest || Kind == ScheduleKind.Holiday || IsPublicHoliday;
}

public enum PreferenceKind { Prefer, Avoid, Unavailable }

public static class PreferenceDisplay
{
    public static string ToDisplayName(this PreferenceKind kind) => kind switch
    {
        PreferenceKind.Prefer => "Preferred",
        PreferenceKind.Avoid => "Avoid if possible",
        _ => "Unavailable (must be avoided)"
    };

    public static string ToServerValue(this PreferenceKind kind) => kind.ToString();

    public static PreferenceKind FromServerValue(string? value) =>
        Enum.TryParse<PreferenceKind>(value, ignoreCase: true, out var k) ? k : PreferenceKind.Prefer;
}

public record PreferenceKindOption(PreferenceKind Kind, string Name)
{
    public override string ToString() => Name;
}

/// <summary>Preferensi shift karyawan yang dipakai penyusun jadwal.</summary>
public class ShiftPreference
{
    public int Id { get; set; }
    public PreferenceKind Kind { get; set; }
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }
    /// <summary>Hari dalam format server, mis. "Mon,Tue"; kosong berarti setiap hari.</summary>
    public string? DaysOfWeek { get; set; }
    public int Weight { get; set; }
    public string? Reason { get; set; }
    public bool IsActive { get; set; } = true;

    [JsonIgnore] public string KindName => Kind.ToDisplayName();

    [JsonIgnore]
    public string PeriodText => (FromDate, ToDate) switch
    {
        ({ } f, { } t) => $"{f:dd MMM yyyy} – {t:dd MMM yyyy}",
        ({ } f, null) => $"From {f:dd MMM yyyy}",
        (null, { } t) => $"Until {t:dd MMM yyyy}",
        _ => "No date limit"
    };

    [JsonIgnore]
    public string DaysText => string.IsNullOrWhiteSpace(DaysOfWeek) ? "Every day" : DaysOfWeek!.Replace(",", ", ");
    [JsonIgnore] public bool HasReason => !string.IsNullOrWhiteSpace(Reason);
}

public record NewShiftPreferenceRequest(PreferenceKind Kind, DateTime FromDate, DateTime ToDate,
                                        IReadOnlyList<DayOfWeek> Days, int Weight, string? Reason);
