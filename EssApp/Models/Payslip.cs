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

    [JsonIgnore] public string PeriodText => Period.ToString("MMMM yyyy");
    [JsonIgnore] public string PayDateText => $"Dibayar {PayDate:dd MMM yyyy}";
    [JsonIgnore] public IEnumerable<PayslipItem> Earnings => Items.Where(i => !i.IsDeduction);
    [JsonIgnore] public IEnumerable<PayslipItem> Deductions => Items.Where(i => i.IsDeduction);
    [JsonIgnore] public decimal GrossPay => Earnings.Sum(i => i.Amount);
    [JsonIgnore] public decimal TotalDeductions => Deductions.Sum(i => i.Amount);
    [JsonIgnore] public decimal NetPay => GrossPay - TotalDeductions;
}
