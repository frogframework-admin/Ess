using System.Text.Json.Serialization;

namespace EssApp.Models;

public enum ClaimType { Medical, Optical, Training, BusinessTravel, Other }

public enum ClaimStatus { Pending, Approved, Rejected, Paid, Cancelled }

public static class ClaimDisplay
{
    public static string ToDisplayName(this ClaimType type) => type switch
    {
        ClaimType.Medical => "Rawat Jalan",
        ClaimType.Optical => "Kacamata",
        ClaimType.Training => "Pelatihan & Sertifikasi",
        ClaimType.BusinessTravel => "Perjalanan Dinas",
        ClaimType.Other => "Lainnya",
        _ => type.ToString()
    };

    public static string ToDisplayName(this ClaimStatus status) => status switch
    {
        ClaimStatus.Pending => "Menunggu",
        ClaimStatus.Approved => "Disetujui",
        ClaimStatus.Rejected => "Ditolak",
        ClaimStatus.Paid => "Dibayar",
        ClaimStatus.Cancelled => "Dibatalkan",
        _ => status.ToString()
    };
}

/// <summary>Plafon tahunan per jenis klaim (hanya jenis yang memiliki batas).</summary>
public class ClaimLimit
{
    public ClaimType Type { get; set; }
    public decimal AnnualLimit { get; set; }
    public decimal Used { get; set; }

    [JsonIgnore] public decimal Remaining => Math.Max(0, AnnualLimit - Used);
    [JsonIgnore] public string TypeName => Type.ToDisplayName();
    [JsonIgnore] public double UsageRatio => AnnualLimit == 0 ? 0 : (double)Math.Min(1, Used / AnnualLimit);
    [JsonIgnore] public string UsageText => $"Terpakai {Used:C0} dari {AnnualLimit:C0}";
}

public class Claim
{
    public int Id { get; set; }

    public int EmployeeId { get; set; }
    public string EmployeeName { get; set; } = string.Empty;
    public string EmployeeNo { get; set; } = string.Empty;
    public string EmployeePosition { get; set; } = string.Empty;

    public ClaimType Type { get; set; }
    public DateTime ExpenseDate { get; set; }
    public decimal Amount { get; set; }
    public string Description { get; set; } = string.Empty;
    public string ReceiptFileName { get; set; } = string.Empty;
    public string ReceiptContentType { get; set; } = "image/jpeg";

    public ClaimStatus Status { get; set; }
    public DateTime CreatedAt { get; set; }
    public string? ApproverName { get; set; }
    public string? ApproverNote { get; set; }
    public DateTime? DecidedAt { get; set; }
    public DateTime? PaidAt { get; set; }

    [JsonIgnore] public string TypeName => Type.ToDisplayName();
    [JsonIgnore] public string StatusName => Status.ToDisplayName();
    [JsonIgnore] public bool IsPending => Status == ClaimStatus.Pending;
    [JsonIgnore] public bool IsReceiptPdf => ReceiptContentType.Contains("pdf", StringComparison.OrdinalIgnoreCase);
    [JsonIgnore] public bool HasApproverNote => !string.IsNullOrWhiteSpace(ApproverNote);
    [JsonIgnore] public string ExpenseDateText => $"Tgl. transaksi {ExpenseDate:dd MMM yyyy}";

    [JsonIgnore]
    public string EmployeeInitials =>
        string.Concat(EmployeeName.Split(' ', StringSplitOptions.RemoveEmptyEntries)
                                  .Take(2)
                                  .Select(p => char.ToUpperInvariant(p[0])));

    [JsonIgnore]
    public string StatusDetailText => Status switch
    {
        ClaimStatus.Pending => $"Menunggu persetujuan {ApproverName}",
        ClaimStatus.Approved => $"Disetujui {DecidedAt:dd MMM yyyy} • dibayarkan bersama gaji berikutnya",
        ClaimStatus.Paid => $"Dibayarkan {PaidAt:dd MMM yyyy} bersama gaji",
        ClaimStatus.Rejected => $"Ditolak oleh {ApproverName} • {DecidedAt:dd MMM yyyy}",
        ClaimStatus.Cancelled => "Dibatalkan oleh pemohon",
        _ => StatusName
    };
}

public record NewClaimRequest(ClaimType Type, DateTime ExpenseDate, decimal Amount, string Description);

/// <summary>Berkas bukti (foto atau PDF) yang diunggah bersama klaim.</summary>
public record ReceiptFile(string FileName, string ContentType, byte[] Data)
{
    public bool IsPdf => ContentType.Contains("pdf", StringComparison.OrdinalIgnoreCase);
    public string SizeText => Data.Length >= 1024 * 1024
        ? $"{Data.Length / 1024d / 1024d:F1} MB"
        : $"{Math.Max(1, Data.Length / 1024)} KB";
}

public record ClaimTypeOption(ClaimType Type, string Name)
{
    public override string ToString() => Name;
}
