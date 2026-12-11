using System.Collections.ObjectModel;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EssApp.Models;
using EssApp.Services;

namespace EssApp.ViewModels;

public partial class PayslipViewModel : BaseViewModel
{
    private readonly IEssApiService _api;

    public List<int> Years { get; } =
        Enumerable.Range(0, 5).Select(i => DateTime.Today.Year - i).ToList();

    [ObservableProperty]
    private int selectedYear = DateTime.Today.Year;

    public ObservableCollection<Payslip> Payslips { get; } = new();

    public PayslipViewModel(IEssApiService api, IDialogService dialog) : base(dialog)
    {
        _api = api;
    }

    partial void OnSelectedYearChanged(int value) => _ = LoadAsync();

    public Task LoadAsync() => RunAsync(LoadCoreAsync);

    [RelayCommand]
    private Task RefreshAsync() => RunAsync(LoadCoreAsync);

    private async Task LoadCoreAsync()
    {
        var items = await _api.GetPayslipsAsync(SelectedYear);
        Payslips.Clear();
        foreach (var p in items) Payslips.Add(p);
    }

    [RelayCommand]
    private Task OpenDetailAsync(Payslip? payslip) =>
        payslip is null
            ? Task.CompletedTask
            : Shell.Current.GoToAsync(AppShell.Routes.PayslipDetail,
                new Dictionary<string, object> { ["Payslip"] = payslip });
}

public partial class PayslipDetailViewModel : BaseViewModel, IQueryAttributable
{
    [ObservableProperty]
    private Payslip? payslip;

    /// <summary>Nominal disembunyikan secara default; pengguna bisa menampilkannya sementara.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ToggleAmountsText))]
    private bool showAmounts;

    public string ToggleAmountsText => ShowAmounts ? "Hide" : "Show";

    [RelayCommand]
    private void ToggleAmounts() => ShowAmounts = !ShowAmounts;

    private readonly IEssApiService _api;

    public PayslipDetailViewModel(IEssApiService api, IDialogService dialog) : base(dialog) => _api = api;

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("Payslip", out var value) && value is Payslip p)
        {
            ShowAmounts = false;
            Payslip = p;
            _ = LoadDetailAsync(p);
        }
    }

    /// <summary>Memuat rincian lengkap; bila gagal, ringkasan dari daftar tetap tampil.</summary>
    private Task LoadDetailAsync(Payslip summary) => RunAsync(async () =>
    {
        var detail = await _api.GetPayslipDetailAsync(summary);
        if (ReferenceEquals(Payslip, summary)) Payslip = detail;
    });

    [RelayCommand]
    private Task OpenPdfAsync() => RunAsync(async () =>
    {
        if (Payslip is not { } payslip) return;
        var path = await _api.DownloadPayslipPdfAsync(payslip);
        await Share.Default.RequestAsync(new ShareFileRequest
        {
            Title = $"Payslip {payslip.PeriodText}",
            File = new ShareFile(path, "application/pdf")
        });
    });

    [RelayCommand]
    private async Task ShareAsync()
    {
        if (Payslip is null) return;

        var sb = new StringBuilder();
        sb.AppendLine($"Payslip {Payslip.PeriodText}");
        sb.AppendLine();
        sb.AppendLine("EARNINGS");
        foreach (var i in Payslip.Earnings) sb.AppendLine($"  {i.Name}: {i.Amount:C0}");
        sb.AppendLine($"Total Earnings: {Payslip.GrossPay:C0}");
        sb.AppendLine();
        sb.AppendLine("DEDUCTIONS");
        foreach (var i in Payslip.Deductions) sb.AppendLine($"  {i.Name}: {i.Amount:C0}");
        sb.AppendLine($"Total Deductions: {Payslip.TotalDeductions:C0}");
        sb.AppendLine();
        sb.AppendLine($"NET PAY: {Payslip.NetPay:C0}");

        await Share.Default.RequestAsync(new ShareTextRequest
        {
            Title = $"Payslip {Payslip.PeriodText}",
            Text = sb.ToString()
        });
    }
}
