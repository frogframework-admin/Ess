using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.Input;
using EssApp.Models;
using EssApp.Services;

namespace EssApp.ViewModels;

public partial class LeaveViewModel : BaseViewModel
{
    private readonly IEssApiService _api;

    public ObservableCollection<LeaveBalance> Balances { get; } = new();
    public ObservableCollection<LeaveRequest> Requests { get; } = new();

    public LeaveViewModel(IEssApiService api, IDialogService dialog) : base(dialog)
    {
        _api = api;
    }

    public Task LoadAsync() => RunAsync(LoadCoreAsync);

    [RelayCommand]
    private Task RefreshAsync() => RunAsync(LoadCoreAsync);

    private async Task LoadCoreAsync()
    {
        var balanceTask = _api.GetLeaveBalancesAsync();
        var requestTask = _api.GetLeaveRequestsAsync();
        await Task.WhenAll(balanceTask, requestTask);

        Balances.Clear();
        foreach (var b in balanceTask.Result) Balances.Add(b);

        Requests.Clear();
        foreach (var r in requestTask.Result) Requests.Add(r);
    }

    [RelayCommand]
    private Task NewRequestAsync() => Shell.Current.GoToAsync(AppShell.Routes.NewLeave);

    [RelayCommand]
    private async Task CancelRequestAsync(LeaveRequest? request)
    {
        if (request is null) return;

        var ok = await Dialog.ConfirmAsync("Batalkan pengajuan",
            $"Batalkan {request.TypeName} tanggal {request.StartDate:dd MMM yyyy}?",
            "Batalkan", "Tidak");
        if (!ok) return;

        await RunAsync(async () =>
        {
            await _api.CancelLeaveRequestAsync(request.Id);
            await LoadCoreAsync();
        });
    }
}
