using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EssApp.Models;
using EssApp.Services;

namespace EssApp.ViewModels;

public partial class ShiftSwapListViewModel : BaseViewModel
{
    private readonly IEssApiService _api;

    public ObservableCollection<ShiftSwap> Incoming { get; } = new();
    public ObservableCollection<ShiftSwap> Outgoing { get; } = new();

    public ShiftSwapListViewModel(IEssApiService api, IDialogService dialog) : base(dialog) => _api = api;

    public Task LoadAsync() => RunAsync(LoadCoreAsync);

    [RelayCommand]
    private Task RefreshAsync() => RunAsync(LoadCoreAsync);

    private async Task LoadCoreAsync()
    {
        var list = await _api.GetShiftSwapsAsync();
        Incoming.Clear();
        foreach (var x in list.Incoming) Incoming.Add(x);
        Outgoing.Clear();
        foreach (var x in list.Outgoing) Outgoing.Add(x);
    }

    [RelayCommand]
    private Task NewRequestAsync() => Shell.Current.GoToAsync(AppShell.Routes.NewShiftSwap);

    [RelayCommand]
    private async Task AcceptAsync(ShiftSwap? swap)
    {
        if (swap is null) return;
        var ok = await Dialog.ConfirmAsync("Accept shift swap",
            $"Accept {swap.OtherName}'s request for {swap.DateText}? The request will then be forwarded to the manager.", "Accept", "Cancel");
        if (!ok) return;

        await RunAsync(async () =>
        {
            await _api.AnswerShiftSwapAsync(swap.Id, "accept", null);
            await LoadCoreAsync();
        });
    }

    [RelayCommand]
    private async Task DeclineAsync(ShiftSwap? swap)
    {
        if (swap is null) return;
        var reason = await Dialog.PromptAsync("Reject shift swap", "Enter the rejection reason.", "Reject", "Cancel", "Reason");
        if (reason is null) return;
        if (reason.Trim().Length < 3)
        {
            await Dialog.AlertAsync("Reason required", "Enter a rejection reason so your coworker knows why.");
            return;
        }

        await RunAsync(async () =>
        {
            await _api.AnswerShiftSwapAsync(swap.Id, "decline", reason.Trim());
            await LoadCoreAsync();
        });
    }

    [RelayCommand]
    private async Task WithdrawAsync(ShiftSwap? swap)
    {
        if (swap is null) return;
        var ok = await Dialog.ConfirmAsync("Withdraw request",
            $"Withdraw the shift swap request with {swap.OtherName}?", "Withdraw", "No");
        if (!ok) return;

        await RunAsync(async () =>
        {
            await _api.AnswerShiftSwapAsync(swap.Id, "withdraw", null);
            await LoadCoreAsync();
        });
    }
}

public partial class NewShiftSwapViewModel : BaseViewModel
{
    private readonly IEssApiService _api;

    public DateTime MinDate => DateTime.Today;

    [ObservableProperty] private string targetEmployeeNo = string.Empty;
    [ObservableProperty] private DateTime? swapDate = DateTime.Today.AddDays(1);
    [ObservableProperty] private DateTime? targetSwapDate = DateTime.Today.AddDays(1);
    [ObservableProperty] private string reason = string.Empty;

    public NewShiftSwapViewModel(IEssApiService api, IDialogService dialog) : base(dialog) => _api = api;

    partial void OnSwapDateChanged(DateTime? value)
    {
        if (value is { } d && (TargetSwapDate is null || TargetSwapDate < d)) TargetSwapDate = d;
    }

    [RelayCommand]
    private async Task SubmitAsync()
    {
        if (string.IsNullOrWhiteSpace(TargetEmployeeNo))
        {
            await Dialog.AlertAsync("Validation", "Enter the coworker's employee ID for the shift swap.");
            return;
        }
        if (SwapDate is not { } date || date.Date < DateTime.Today)
        {
            await Dialog.AlertAsync("Validation", "Select a shift swap date (cannot be in the past).");
            return;
        }
        if (Reason.Trim().Length < 5)
        {
            await Dialog.AlertAsync("Validation", "Reason must be at least 5 characters.");
            return;
        }

        await RunAsync(async () =>
        {
            await _api.SubmitShiftSwapAsync(new NewShiftSwapRequest(TargetEmployeeNo.Trim(), date.Date, TargetSwapDate?.Date, Reason.Trim()));
            await Dialog.AlertAsync("Request sent", "Your coworker must respond first, then the manager approves.");
            Reason = string.Empty;
            await Shell.Current.GoToAsync("..");
        });
    }
}
