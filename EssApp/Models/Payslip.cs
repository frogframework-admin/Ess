using System.Text.Json.Serialization;

namespace EssApp.Models;

public class PayslipItem
{
    public PayslipItem() { }

    public PayslipItem(string name, decimal amount, bool isDeduction = false)
    {
        Name = name;
        Amount = amount;
        IsDeduction = isDeduction;
    }

    public string Name { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public bool IsDeduction { get; set; }
}

public class Payslip
{
    public int Id { get; set; }
    public DateTime Period { get; set; }
    public DateTime PayDate { get; set; }
    public List<PayslipItem> Items { get; set; } = new();

    /// <summary>Gaji bersih resmi dari server; bila null dihitung dari item.</summary>
    public decimal? ServerNetPay { get; set; }
    /// <summary>Alamat PDF slip di server (relatif terhadap alamat API); null pada mode demo.</summary>
    public string? PdfUrl { get; set; }
    /// <summary>True bila rincian lengkap sudah dimuat dari server.</summary>
    public bool HasFullDetail { get; set; }

    [JsonIgnore] public bool HasPdf => !string.IsNullOrWhiteSpace(PdfUrl);

    [JsonIgnore] public string PeriodText => Period.ToString("MMMM yyyy");
    [JsonIgnore] public string PayDateText => $"Dibayar {PayDate:dd MMM yyyy}";
    [JsonIgnore] public IEnumerable<PayslipItem> Earnings => Items.Where(i => !i.IsDeduction);
    [JsonIgnore] public IEnumerable<PayslipItem> Deductions => Items.Where(i => i.IsDeduction);
    [JsonIgnore] public decimal GrossPay => Earnings.Sum(i => i.Amount);
    [JsonIgnore] public decimal TotalDeductions => Deductions.Sum(i => i.Amount);
    [JsonIgnore] public decimal NetPay => ServerNetPay ?? GrossPay - TotalDeductions;
}
