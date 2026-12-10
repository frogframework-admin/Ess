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
    [JsonIgnore] public string HoursText => $"{Hours:0.#} hr(s)";
    [JsonIgnore] public string StatusName => Status.ToDisplayName();
    [JsonIgnore] public bool CanCancel => Status == LeaveStatus.Pending;
    [JsonIgnore] public bool HasApproverNote => !string.IsNullOrWhiteSpace(ApproverNote);
}

public record NewOvertimeRequest(DateTime Date, decimal Hours, string Reason);

/// <summary>Pilihan durasi lembur pada form (kelipatan 0,5 jam).</summary>
public record HourOption(decimal Hours)
{
    public override string ToString() => $"{Hours:0.#} hr(s)";
}

public enum CorrectionType { MissingIn, MissingOut, MissingBoth, WrongIn, WrongOut, WrongBoth }

public static class CorrectionDisplay
{
    public static string ToDisplayName(this CorrectionType type) => type switch
    {
        CorrectionType.MissingIn => "Missing clock-in",
        CorrectionType.MissingOut => "Missing clock-out",
        CorrectionType.MissingBoth => "Missing clock-in & out",
        CorrectionType.WrongIn => "Wrong clock-in time",
        CorrectionType.WrongOut => "Wrong clock-out time",
        CorrectionType.WrongBoth => "Wrong clock-in & out times",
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
        $"Recorded: in {Format(RecordedCheckIn)} • out {Format(RecordedCheckOut)}";

    [JsonIgnore]
    public string RequestedText =>
        $"Requested: in {Format(RequestedCheckIn)} • out {Format(RequestedCheckOut)}";

    private static string Format(DateTime? time) => time?.ToString("HH:mm") ?? "—";
}

/// <param name="CheckIn">Jam masuk yang benar (null bila tidak diubah).</param>
/// <param name="CheckOut">Jam pulang yang benar (null bila tidak diubah).</param>
public record NewCorrectionRequest(DateTime Date, CorrectionType Type, TimeSpan? CheckIn, TimeSpan? CheckOut, string Reason);

public record CorrectionTypeOption(CorrectionType Type, string Name)
{
    public override string ToString() => Name;
}
