using System.Text.Json.Serialization;

namespace EssApp.Models;

/// <summary>Pengajuan lembur milik karyawan. Status memakai <see cref="LeaveStatus"/> (Menunggu/Disetujui/Ditolak/Dibatalkan).</summary>
public class OvertimeRequest
{
    public int Id { get; set; }
    public DateTime Date { get; set; }
    public decimal Hours { get; set; }
    public string Reason { get; set; } = string.Empty;
    public LeaveStatus Status { get; set; }
    public DateTime CreatedAt { get; set; }
    public string? ApproverName { get; set; }
    public string? ApproverNote { get; set; }
    public DateTime? DecidedAt { get; set; }

    [JsonIgnore] public string DateText => Date.ToString("dddd, dd MMM yyyy");
    [JsonIgnore] public string HoursText => $"{Hours:0.#} hours";
    [JsonIgnore] public string StatusName => Status.ToDisplayName();
    [JsonIgnore] public bool CanCancel => Status == LeaveStatus.Pending;
    [JsonIgnore] public bool HasApproverNote => !string.IsNullOrWhiteSpace(ApproverNote);
}

public enum OvertimeDayType { Working, RestDay, ShortestDayHoliday }

public static class OvertimeDisplay
{
    public static string ToDisplayName(this OvertimeDayType t) => t switch
    {
        OvertimeDayType.Working => "Working day",
        OvertimeDayType.RestDay => "Rest day / public holiday",
        OvertimeDayType.ShortestDayHoliday => "Public holiday on the shortest working day (6-day workweek)",
        _ => t.ToString()
    };

    /// <summary>Nilai pilihan <c>day_type</c> di server FrogFrame.</summary>
    public static string ToServerValue(this OvertimeDayType t) => t switch
    {
        OvertimeDayType.RestDay => "Rest day or public holiday",
        OvertimeDayType.ShortestDayHoliday => "Public holiday on the shortest working day",
        _ => "Working day"
    };
}

public record DayTypeOption(OvertimeDayType Type, string Name)
{
    public override string ToString() => Name;
}

public record NewOvertimeRequest(DateTime Date, decimal Hours, string Reason, OvertimeDayType DayType = OvertimeDayType.Working);

/// <summary>Pilihan durasi lembur pada form (kelipatan 0,5 jam).</summary>
public record HourOption(decimal Hours)
{
    public override string ToString() => $"{Hours:0.#} hours";
}

public enum CorrectionType { MissingIn, MissingOut, MissingBoth, WrongIn, WrongOut, WrongBoth }

public static class CorrectionDisplay
{
    public static string ToDisplayName(this CorrectionType type) => type switch
    {
        CorrectionType.MissingIn => "Missing clock-in",
        CorrectionType.MissingOut => "Missing clock-out",
        CorrectionType.MissingBoth => "Missing clock-in and clock-out",
        CorrectionType.WrongIn => "Incorrect clock-in time",
        CorrectionType.WrongOut => "Incorrect clock-out time",
        CorrectionType.WrongBoth => "Incorrect clock-in and clock-out times",
        _ => type.ToString()
    };

    /// <summary>Nilai pilihan <c>correction_type</c> di server FrogFrame.</summary>
    public static string ToServerValue(this CorrectionType type) => type switch
    {
        CorrectionType.MissingIn => "Missing clock-in",
        CorrectionType.MissingOut => "Missing clock-out",
        CorrectionType.MissingBoth => "Missing both",
        CorrectionType.WrongIn => "Wrong clock-in time",
        CorrectionType.WrongOut => "Wrong clock-out time",
        CorrectionType.WrongBoth => "Wrong times",
        _ => "Missing both"
    };

    public static CorrectionType FromServerValue(string? value) => value?.Trim().ToLowerInvariant() switch
    {
        "missing clock-in" => CorrectionType.MissingIn,
        "missing clock-out" => CorrectionType.MissingOut,
        "wrong clock-in time" => CorrectionType.WrongIn,
        "wrong clock-out time" => CorrectionType.WrongOut,
        "wrong times" => CorrectionType.WrongBoth,
        _ => CorrectionType.MissingBoth
    };

    public static bool NeedsCheckIn(this CorrectionType type) =>
        type is CorrectionType.MissingIn or CorrectionType.MissingBoth or CorrectionType.WrongIn or CorrectionType.WrongBoth;

    public static bool NeedsCheckOut(this CorrectionType type) =>
        type is CorrectionType.MissingOut or CorrectionType.MissingBoth or CorrectionType.WrongOut or CorrectionType.WrongBoth;
}

/// <summary>Pengajuan koreksi absensi (lupa absen atau jam salah) beserta status persetujuannya.</summary>
public class AttendanceCorrection
{
    public int Id { get; set; }
    public DateTime Date { get; set; }
    public CorrectionType Type { get; set; }
    public DateTime? RecordedCheckIn { get; set; }
    public DateTime? RecordedCheckOut { get; set; }
    public DateTime? RequestedCheckIn { get; set; }
    public DateTime? RequestedCheckOut { get; set; }
    public string Reason { get; set; } = string.Empty;
    public LeaveStatus Status { get; set; }
    public string? ApproverName { get; set; }
    public DateTime? DecidedAt { get; set; }

    [JsonIgnore] public string TypeName => Type.ToDisplayName();
    [JsonIgnore] public string DateText => Date.ToString("dddd, dd MMM yyyy");
    [JsonIgnore] public string StatusName => Status.ToDisplayName();
    [JsonIgnore] public bool CanCancel => Status == LeaveStatus.Pending;

    [JsonIgnore]
    public string RecordedText =>
        $"Recorded: clock-in {Format(RecordedCheckIn)} • clock-out {Format(RecordedCheckOut)}";

    [JsonIgnore]
    public string RequestedText =>
        $"Requested: clock-in {Format(RequestedCheckIn)} • clock-out {Format(RequestedCheckOut)}";

    private static string Format(DateTime? time) => time?.ToString("HH:mm") ?? "—";
}

/// <param name="CheckIn">Jam masuk yang benar (null bila tidak diubah).</param>
/// <param name="CheckOut">Jam pulang yang benar (null bila tidak diubah).</param>
public record NewCorrectionRequest(DateTime Date, CorrectionType Type, TimeSpan? CheckIn, TimeSpan? CheckOut, string Reason, ReceiptFile? Attachment = null);

public record CorrectionTypeOption(CorrectionType Type, string Name)
{
    public override string ToString() => Name;
}

/// <summary>Satu baris label/nilai pada detail persetujuan generik.</summary>
public record DetailLine(string Label, string Value);

/// <summary>Pengajuan selain cuti dan klaim yang menunggu keputusan atasan (lembur, koreksi absensi, tukar shift, dsb.).</summary>
public class OtherApproval
{
    public int Id { get; set; }
    public string Doctype { get; set; } = string.Empty;
    public string DocName { get; set; } = string.Empty;
    public string TypeName { get; set; } = string.Empty;
    public string EmployeeName { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Reason { get; set; } = string.Empty;
    public LeaveStatus Status { get; set; }
    public string? StateText { get; set; }
    public DateTime CreatedAt { get; set; }
    public List<DetailLine> Details { get; set; } = new();

    [JsonIgnore] public string StatusName => Status.ToDisplayName();
    [JsonIgnore] public bool IsPending => Status == LeaveStatus.Pending;
    [JsonIgnore] public bool HasReason => !string.IsNullOrWhiteSpace(Reason);

    [JsonIgnore]
    public string EmployeeInitials =>
        string.Concat(EmployeeName.Split(' ', StringSplitOptions.RemoveEmptyEntries)
                                  .Take(2).Select(p => char.ToUpperInvariant(p[0])));
}

public record NewShiftSwapRequest(string TargetEmployeeNo, DateTime SwapDate, DateTime? TargetSwapDate, string Reason);

/// <summary>Tukar shift. <see cref="IsIncoming"/> = diminta rekan kepada saya.</summary>
public class ShiftSwap
{
    public int Id { get; set; }
    public bool IsIncoming { get; set; }
    public string OtherName { get; set; } = string.Empty;
    public DateTime SwapDate { get; set; }
    public DateTime? TargetSwapDate { get; set; }
    public string? RequesterShift { get; set; }
    public string? TargetShift { get; set; }
    public string? Reason { get; set; }
    public string State { get; set; } = string.Empty;
    public LeaveStatus Status { get; set; }

    /// <summary>Menunggu jawaban rekan (saya sebagai penerima) – boleh terima atau tolak.</summary>
    public bool AwaitingMyAnswer { get; set; }
    /// <summary>Saya pemohon dan masih bisa menarik.</summary>
    public bool CanWithdraw { get; set; }

    [JsonIgnore] public string Heading => IsIncoming ? $"Request from {OtherName}" : $"Swap with {OtherName}";
    [JsonIgnore] public string DateText => TargetSwapDate is { } t && t != SwapDate
        ? $"{SwapDate:dd MMM yyyy} ⇄ {t:dd MMM yyyy}" : SwapDate.ToString("dddd, dd MMM yyyy");
    [JsonIgnore] public string ShiftText => $"Shift: {RequesterShift ?? "—"} ⇄ {TargetShift ?? "—"}";
    [JsonIgnore] public string StatusName => string.IsNullOrWhiteSpace(State) ? Status.ToDisplayName() : State;
}

public class ShiftSwapList
{
    public List<ShiftSwap> Incoming { get; set; } = new();
    public List<ShiftSwap> Outgoing { get; set; } = new();
}
