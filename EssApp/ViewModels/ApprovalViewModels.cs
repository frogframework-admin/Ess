using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EssApp.Models;
using EssApp.Services;

namespace EssApp.ViewModels;

/// <summary>Kotak masuk persetujuan tim (cuti & klaim) – khusus atasan.</summary>
public partial class ApprovalListViewModel : BaseViewModel, IQueryAttributable
{
    private readonly IEssApiService _api;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsLeaveCategory), nameof(EmptyText), nameof(PendingCount))]
    private bool isClaimCategory;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsHistoryTab), nameof(EmptyText))]
    private bool isPendingTab = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PendingCount))]
    private int pendingLeaveCount;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PendingCount))]
    private int pendingClaimCount;

    public bool IsLeaveCategory => !IsClaimCategory;
    public bool IsHistoryTab => !IsPendingTab;
    public int PendingCount => IsClaimCategory ? PendingClaimCount : PendingLeaveCount;

    public string EmptyText => (IsPendingTab, IsClaimCategory) switch
    {
        (true, false) => "No pending leave requests. 🎉",
        (true, true) => "No pending claims. 🎉",
        (false, false) => "No leave approval history yet.",
        _ => "No claim approval history yet."
    };

    public ObservableCollection<LeaveRequest> Items { get; } = new();
    public ObservableCollection<Claim> ClaimItems { get; } = new();

    public ApprovalListViewModel(IEssApiService api, IDialogService dialog) : base(dialog)
    {
        _api = api;
    }

    /// <summary>Dibuka dari notifikasi: parameter "Category" = "leave" / "claim".</summary>
    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("Category", out var value) && value is string category)
        {
            IsClaimCategory = category == "claim";
            IsPendingTab = true;
        }
    }

    public Task LoadAsync() => RunAsync(LoadCoreAsync);

    [RelayCommand]
    private Task RefreshAsync() => RunAsync(LoadCoreAsync);

    private async Task LoadCoreAsync()
    {
        // Hitungan badge selalu diperbarui untuk kedua kategori
        var pendingLeavesTask = _api.GetApprovalsAsync(pendingOnly: true);
        var pendingClaimsTask = _api.GetClaimApprovalsAsync(pendingOnly: true);
        await Task.WhenAll(pendingLeavesTask, pendingClaimsTask);
        PendingLeaveCount = pendingLeavesTask.Result.Count;
        PendingClaimCount = pendingClaimsTask.Result.Count;

        if (IsClaimCategory)
        {
            var claims = IsPendingTab ? pendingClaimsTask.Result : await _api.GetClaimApprovalsAsync(false);
            ClaimItems.Clear();
            foreach (var c in claims) ClaimItems.Add(c);
        }
        else
        {
            var leaves = IsPendingTab ? pendingLeavesTask.Result : await _api.GetApprovalsAsync(false);
            Items.Clear();
            foreach (var l in leaves) Items.Add(l);
        }
    }

    [RelayCommand]
    private Task ShowLeaveCategoryAsync()
    {
        if (IsLeaveCategory) return Task.CompletedTask;
        IsClaimCategory = false;
        return LoadAsync();
    }

    [RelayCommand]
    private Task ShowClaimCategoryAsync()
    {
        if (IsClaimCategory) return Task.CompletedTask;
        IsClaimCategory = true;
        return LoadAsync();
    }

    [RelayCommand]
    private Task ShowPendingAsync()
    {
        if (IsPendingTab) return Task.CompletedTask;
        IsPendingTab = true;
        return LoadAsync();
    }

    [RelayCommand]
    private Task ShowHistoryAsync()
    {
        if (IsHistoryTab) return Task.CompletedTask;
        IsPendingTab = false;
        return LoadAsync();
    }

    // ---------- Cuti ----------
    [RelayCommand]
    private Task OpenDetailAsync(LeaveRequest? request) =>
        request is null
            ? Task.CompletedTask
            : Shell.Current.GoToAsync(AppShell.Routes.ApprovalDetail,
                new Dictionary<string, object> { ["Id"] = request.Id });

    [RelayCommand]
    private async Task QuickApproveAsync(LeaveRequest? request)
    {
        if (request is null) return;

        var ok = await Dialog.ConfirmAsync("Approve leave",
            $"Approve {request.TypeName} for {request.EmployeeName}\n{request.DateRangeText}?",
            "Approve", "Cancel");
        if (!ok) return;

        await RunAsync(async () =>
        {
            await _api.ApproveLeaveAsync(request.Id, null);
            Items.Remove(request);
            PendingLeaveCount = Items.Count;
        });
    }

    // ---------- Klaim ----------
    [RelayCommand]
    private Task OpenClaimDetailAsync(Claim? claim) =>
        claim is null
            ? Task.CompletedTask
            : Shell.Current.GoToAsync(AppShell.Routes.ClaimDetail,
                new Dictionary<string, object> { ["Id"] = claim.Id });

    [RelayCommand]
    private async Task QuickApproveClaimAsync(Claim? claim)
    {
        if (claim is null) return;

        var ok = await Dialog.ConfirmAsync("Approve claim",
            $"Approve {claim.TypeName} claim for {claim.EmployeeName} ({claim.Amount:C0})?\n\nRecommended to review the receipt photo first.",
            "Approve", "Cancel");
        if (!ok) return;

        await RunAsync(async () =>
        {
            await _api.ApproveClaimAsync(claim.Id, null);
            ClaimItems.Remove(claim);
            PendingClaimCount = ClaimItems.Count;
        });
    }
}

/// <summary>Detail pengajuan + keputusan setujui/tolak.</summary>
public partial class ApprovalDetailViewModel : BaseViewModel, IQueryAttributable
{
    private readonly IEssApiService _api;
    private int _leaveId;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Request), nameof(CanDecide), nameof(IsDecided),
                              nameof(HasConflicts), nameof(Conflicts), nameof(BalanceText),
                              nameof(IsBalanceInsufficient))]
    private ApprovalDetail? detail;

    [ObservableProperty]
    private string note = string.Empty;

    public LeaveRequest? Request => Detail?.Request;
    public bool CanDecide => Request?.Status == LeaveStatus.Pending;
    public bool IsDecided => Request is not null && !CanDecide;
    public IReadOnlyList<LeaveRequest> Conflicts => Detail?.TeamConflicts ?? new List<LeaveRequest>();
    public bool HasConflicts => Conflicts.Count > 0;

    public string BalanceText => Detail?.Balance is { } b
        ? $"Remaining {b.TypeName} balance: {b.Remaining} of {b.Entitlement} day(s) (includes this request)"
        : "This leave type does not deduct from balance.";

    /// <summary>Saldo habis/minus – tanda peringatan untuk atasan.</summary>
    public bool IsBalanceInsufficient => Detail?.Balance is { } b && b.Used > b.Entitlement;

    public ApprovalDetailViewModel(IEssApiService api, IDialogService dialog) : base(dialog)
    {
        _api = api;
    }

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("Id", out var value) && value is int id)
        {
            _leaveId = id;
            _ = LoadAsync();
        }
    }

    public Task LoadAsync() => RunAsync(async () =>
    {
        Detail = await _api.GetApprovalDetailAsync(_leaveId);
    });

    [RelayCommand]
    private async Task ApproveAsync()
    {
        if (Request is null) return;

        var ok = await Dialog.ConfirmAsync("Approve leave",
            $"Approve {Request.TypeName} for {Request.EmployeeName} ({Request.TotalDays} day(s))?",
            "Approve", "Cancel");
        if (!ok) return;

        await RunAsync(async () =>
        {
            await _api.ApproveLeaveAsync(Request.Id, string.IsNullOrWhiteSpace(Note) ? null : Note.Trim());
            await Dialog.AlertAsync("Approved", $"{Request.EmployeeName}'s leave has been approved.");
            await Shell.Current.GoToAsync("..");
        });
    }

    [RelayCommand]
    private async Task RejectAsync()
    {
        if (Request is null) return;

        if (string.IsNullOrWhiteSpace(Note) || Note.Trim().Length < 5)
        {
            await Dialog.AlertAsync("Reason required",
                "Please enter a rejection reason (at least 5 characters) so the requester can adjust their request.");
            return;
        }

        var ok = await Dialog.ConfirmAsync("Reject leave",
            $"Reject {Request.TypeName} for {Request.EmployeeName}?", "Reject", "Cancel");
        if (!ok) return;

        await RunAsync(async () =>
        {
            await _api.RejectLeaveAsync(Request.Id, Note.Trim());
            await Dialog.AlertAsync("Rejected", "The request has been rejected and the requester will see your reason.");
            await Shell.Current.GoToAsync("..");
        });
    }
}
