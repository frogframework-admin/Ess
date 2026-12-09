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
        ? $"Total {TotalDays} working day(s)"
        : "Invalid date range";

    public string BalanceInfo
    {
        get
        {
            if (SelectedType is null) return string.Empty;
            var balance = _balances.FirstOrDefault(b => b.Type == SelectedType.Type);
            return balance is null
                ? "This leave type does not deduct from your balance."
                : $"Remaining balance: {balance.Remaining} of {balance.Entitlement} day(s)";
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
            await Dialog.AlertAsync("Validation", "Please select a leave type.");
            return;
        }
        if (StartDate is not { } start || EndDate is not { } end || TotalDays == 0)
        {
            await Dialog.AlertAsync("Validation", "Invalid date range or no working days selected.");
            return;
        }
        if (Reason.Trim().Length < 5)
        {
            await Dialog.AlertAsync("Validation", "Reason must be at least 5 characters.");
            return;
        }

        await RunAsync(async () =>
        {
            await _api.SubmitLeaveRequestAsync(new NewLeaveRequest(SelectedType.Type, start, end, Reason.Trim()));
            await Dialog.AlertAsync("Request submitted", "Your leave request is awaiting manager approval.");
            Reason = string.Empty;
            await Shell.Current.GoToAsync("..");
        });
    }
}
