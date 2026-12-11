using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EssApp.Models;
using EssApp.Services;

namespace EssApp.ViewModels;

public partial class OvertimeListViewModel : BaseViewModel
{
    private readonly IEssApiService _api;

    public ObservableCollection<OvertimeRequest> Requests { get; } = new();

    public OvertimeListViewModel(IEssApiService api, IDialogService dialog) : base(dialog) => _api = api;

    public Task LoadAsync() => RunAsync(LoadCoreAsync);

    [RelayCommand]
    private Task RefreshAsync() => RunAsync(LoadCoreAsync);

    private async Task LoadCoreAsync()
    {
        var items = await _api.GetOvertimeRequestsAsync();
        Requests.Clear();
        foreach (var r in items) Requests.Add(r);
    }

    [RelayCommand]
    private Task NewRequestAsync() => Shell.Current.GoToAsync(AppShell.Routes.NewOvertime);

    [RelayCommand]
    private async Task CancelRequestAsync(OvertimeRequest? request)
    {
        if (request is null) return;
        var ok = await Dialog.ConfirmAsync("Cancel request",
            $"Cancel overtime for {request.Date:dd MMM yyyy}?", "Cancel", "No");
        if (!ok) return;

        await RunAsync(async () =>
        {
            await _api.CancelOvertimeRequestAsync(request.Id);
            await LoadCoreAsync();
        });
    }
}

public partial class NewOvertimeViewModel : BaseViewModel
{
    private readonly IEssApiService _api;

    /// <summary>Server menolak tanggal mendatang; batasi pemilih tanggal ke hari ini.</summary>
    public DateTime MaxDate => DateTime.Today;
    public DateTime MinDate => DateTime.Today.AddDays(-60);

    public IReadOnlyList<HourOption> HourOptions { get; } =
        Enumerable.Range(1, 24).Select(i => new HourOption(i * 0.5m)).ToList();

    public IReadOnlyList<DayTypeOption> DayTypes { get; } =
        Enum.GetValues<OvertimeDayType>().Select(t => new DayTypeOption(t, t.ToDisplayName())).ToList();

    [ObservableProperty] private DateTime? date = DateTime.Today;
    [ObservableProperty] private DayTypeOption? selectedDayType;
    [ObservableProperty] private HourOption? selectedHours;
    [ObservableProperty] private string reason = string.Empty;

    public NewOvertimeViewModel(IEssApiService api, IDialogService dialog) : base(dialog)
    {
        _api = api;
        selectedHours = HourOptions[3]; // 2 jam
        selectedDayType = DayTypes[0];
    }

    [RelayCommand]
    private async Task SubmitAsync()
    {
        if (Date is not { } d || d.Date > DateTime.Today)
        {
            await Dialog.AlertAsync("Validation", "Select an overtime date (cannot be in the future).");
            return;
        }
        if (SelectedHours is null)
        {
            await Dialog.AlertAsync("Validation", "Select the overtime duration.");
            return;
        }
        if (Reason.Trim().Length < 5)
        {
            await Dialog.AlertAsync("Validation", "Reason must be at least 5 characters.");
            return;
        }

        await RunAsync(async () =>
        {
            await _api.SubmitOvertimeRequestAsync(new NewOvertimeRequest(d.Date, SelectedHours.Hours, Reason.Trim(),
                SelectedDayType?.Type ?? OvertimeDayType.Working));
            await Dialog.AlertAsync("Request submitted", "Your overtime request is awaiting manager approval.");
            Reason = string.Empty;
            await Shell.Current.GoToAsync("..");
        });
    }
}
