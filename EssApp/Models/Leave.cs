using System.Text.Json.Serialization;

namespace EssApp.Models;

public enum LeaveType { Annual, Sick, Special, Unpaid }

public enum LeaveStatus { Pending, Approved, Rejected, Cancelled }

public static class LeaveDisplay
{
    public static string ToDisplayName(this LeaveType type) => type switch
    {
        LeaveType.Annual => "Cuti Tahunan",
        LeaveType.Sick => "Cuti Sakit",
        LeaveType.Special => "Cuti Khusus",
        LeaveType.Unpaid => "Cuti Tanpa Upah",
        _ => type.ToString()
    };

    public static string ToDisplayName(this LeaveStatus status) => status switch
    {
        LeaveStatus.Pending => "Menunggu",
        LeaveStatus.Approved => "Disetujui",
        LeaveStatus.Rejected => "Ditolak",
        LeaveStatus.Cancelled => "Dibatalkan",
        _ => status.ToString()
    };
}

public static class WorkingDays
{
    /// <summary>Jumlah hari kerja (Senin–Jumat) antara dua tanggal, inklusif.</summary>
    public static int Count(DateTime start, DateTime end)
    {
        var days = 0;
        for (var d = start.Date; d <= end.Date; d = d.AddDays(1))
            if (d.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday))
                days++;
        return days;
    }
}

public class LeaveBalance
{
    public LeaveType Type { get; set; }
    public int Entitlement { get; set; }
    public int Used { get; set; }

    [JsonIgnore] public int Remaining => Math.Max(0, Entitlement - Used);
    [JsonIgnore] public string TypeName => Type.ToDisplayName();
    [JsonIgnore] public string UsageText => $"Terpakai {Used} dari {Entitlement}";
}

public class LeaveRequest
{
    public int Id { get; set; }

    // Data pemohon (dipakai di layar persetujuan atasan)
    public int EmployeeId { get; set; }
    public string EmployeeName { get; set; } = string.Empty;
    public string EmployeeNo { get; set; } = string.Empty;
    public string EmployeePosition { get; set; } = string.Empty;

    public LeaveType Type { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public int TotalDays { get; set; }
    public string Reason { get; set; } = string.Empty;
    public LeaveStatus Status { get; set; }
    public DateTime CreatedAt { get; set; }
    public string? ApproverName { get; set; }
    public string? ApproverNote { get; set; }
    public DateTime? DecidedAt { get; set; }

    [JsonIgnore]
    public string EmployeeInitials =>
        string.Concat(EmployeeName.Split(' ', StringSplitOptions.RemoveEmptyEntries)
                                  .Take(2)
                                  .Select(p => char.ToUpperInvariant(p[0])));

    [JsonIgnore] public string CreatedText => $"Diajukan {CreatedAt:dd MMM yyyy, HH:mm}";

    [JsonIgnore]
    public string DecisionText => Status switch
    {
        LeaveStatus.Approved or LeaveStatus.Rejected when DecidedAt is not null =>
            $"{StatusName} oleh {ApproverName} • {DecidedAt:dd MMM yyyy}",
        LeaveStatus.Cancelled => "Dibatalkan oleh pemohon",
        _ => $"Menunggu persetujuan {ApproverName}"
    };

    [JsonIgnore] public string TypeName => Type.ToDisplayName();
    [JsonIgnore] public string StatusName => Status.ToDisplayName();
    [JsonIgnore] public bool CanCancel => Status == LeaveStatus.Pending;
    [JsonIgnore] public bool HasApproverNote => !string.IsNullOrWhiteSpace(ApproverNote);

    [JsonIgnore]
    public string DateRangeText => StartDate.Date == EndDate.Date
        ? $"{StartDate:dd MMM yyyy} • {TotalDays} hari"
        : $"{StartDate:dd MMM} – {EndDate:dd MMM yyyy} • {TotalDays} hari";
}

/// <summary>Detail pengajuan untuk layar persetujuan atasan.</summary>
public class ApprovalDetail
{
    public LeaveRequest Request { get; set; } = new();

    /// <summary>Saldo pemohon untuk jenis cuti terkait (null bila tidak memotong saldo).</summary>
    public LeaveBalance? Balance { get; set; }

    /// <summary>Rekan satu tim yang cuti (disetujui/menunggu) pada rentang tanggal yang sama.</summary>
    public List<LeaveRequest> TeamConflicts { get; set; } = new();
}

public record ApprovalDecision(string? Note);

public record NewLeaveRequest(LeaveType Type, DateTime StartDate, DateTime EndDate, string Reason);

public record LeaveTypeOption(LeaveType Type, string Name)
{
    // Dipakai Picker untuk menampilkan teks item
    public override string ToString() => Name;
}
