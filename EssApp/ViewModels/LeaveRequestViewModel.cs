using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EssApp.Models;
using EssApp.Services;

namespace EssApp.ViewModels;

public partial class LeaveRequestViewModel : BaseViewModel
{
    private readonly IEssApiService _api;
    private IReadOnlyList<LeaveBalance> _balances = Array.Empty<LeaveBalance>();

    public IReadOnlyList<LeaveTypeOption> LeaveTypes { get; } =
        Enum.GetValues<LeaveType>().Select(t => new LeaveTypeOption(t, t.ToDisplayName())).ToList();

    /// <summary>Cuti sakit boleh diajukan mundur maksimal 30 hari.</summary>
    public DateTime MinDate => DateTime.Today.AddDays(-30);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(BalanceInfo))]
    private LeaveTypeOption? selectedType;

    // DateTime? karena DatePicker.Date bertipe nullable di .NET MAUI 10
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TotalDays), nameof(TotalDaysText))]
    private DateTime? startDate = DateTime.Today;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TotalDays), nameof(TotalDaysText))]
    private DateTime? endDate = DateTime.Today;

    [ObservableProperty]
    private string reason = string.Empty;

    public int TotalDays =>
        StartDate is { } s && EndDate is { } e && e >= s ? WorkingDays.Count(s, e) : 0;

    public string TotalDaysText => TotalDays > 0
        ? $"Total {TotalDays} hari kerja"
        : "Rentang tanggal tidak valid";

    public string BalanceInfo
    {
        get
        {
            if (SelectedType is null) return string.Empty;
            var balance = _balances.FirstOrDefault(b => b.Type == SelectedType.Type);
            return balance is null
                ? "Jenis cuti ini tidak memotong saldo."
                : $"Sisa saldo: {balance.Remaining} dari {balance.Entitlement} hari";
        }
    }

    public LeaveRequestViewModel(IEssApiService api, IDialogService dialog) : base(dialog)
    {
        _api = api;
    }

    partial void OnStartDateChanged(DateTime? value)
    {
        if (value is { } start && (EndDate is null || EndDate < start))
            EndDate = start;
    }

    public Task InitializeAsync() => RunAsync(async () =>
    {
        _balances = await _api.GetLeaveBalancesAsync();
        SelectedType ??= LeaveTypes[0];
        OnPropertyChanged(nameof(BalanceInfo));
    });

    [RelayCommand]
    private async Task SubmitAsync()
    {
        if (SelectedType is null)
        {
            await Dialog.AlertAsync("Validasi", "Pilih jenis cuti.");
            return;
        }
        if (StartDate is not { } start || EndDate is not { } end || TotalDays == 0)
        {
            await Dialog.AlertAsync("Validasi", "Rentang tanggal tidak valid atau tidak mengandung hari kerja.");
            return;
        }
        if (Reason.Trim().Length < 5)
        {
            await Dialog.AlertAsync("Validasi", "Alasan cuti minimal 5 karakter.");
            return;
        }

        await RunAsync(async () =>
        {
            await _api.SubmitLeaveRequestAsync(new NewLeaveRequest(SelectedType.Type, start, end, Reason.Trim()));
            await Dialog.AlertAsync("Pengajuan terkirim", "Pengajuan cuti Anda menunggu persetujuan atasan.");
            Reason = string.Empty;
            await Shell.Current.GoToAsync("..");
        });
    }
}
