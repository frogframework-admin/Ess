using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EssApp.Models;
using EssApp.Services;

namespace EssApp.ViewModels;

/// <summary>Kotak masuk persetujuan tim (cuti, klaim, dan lainnya) – khusus atasan.</summary>
public partial class ApprovalListViewModel : BaseViewModel, IQueryAttributable
{
    private readonly IEssApiService _api;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsLeaveCategory), nameof(EmptyText), nameof(PendingCount))]
    private bool isClaimCategory;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsLeaveCategory), nameof(EmptyText), nameof(PendingCount))]
    private bool isOtherCategory;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PendingCount))]
    private int pendingOtherCount;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsHistoryTab), nameof(EmptyText))]
    private bool isPendingTab = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PendingCount))]
    private int pendingLeaveCount;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PendingCount))]
    private int pendingClaimCount;

    public bool IsLeaveCategory => !IsClaimCategory && !IsOtherCategory;
    public bool IsHistoryTab => !IsPendingTab;
    public int PendingCount => IsOtherCategory ? PendingOtherCount : IsClaimCategory ? PendingClaimCount : PendingLeaveCount;

    public string EmptyText => (IsPendingTab, IsOtherCategory ? 2 : IsClaimCategory ? 1 : 0) switch
    {
        (true, 0) => "Tidak ada pengajuan cuti yang menunggu. 🎉",
        (true, 1) => "Tidak ada klaim yang menunggu. 🎉",
        (true, _) => "Tidak ada pengajuan lain yang menunggu. 🎉",
        (false, 0) => "Belum ada riwayat persetujuan cuti.",
        (false, 1) => "Belum ada riwayat persetujuan klaim.",
        _ => "Belum ada riwayat persetujuan lainnya."
    };

    public ObservableCollection<LeaveRequest> Items { get; } = new();
    public ObservableCollection<Claim> ClaimItems { get; } = new();
    public ObservableCollection<OtherApproval> OtherItems { get; } = new();

    public ApprovalListViewModel(IEssApiService api, IDialogService dialog) : base(dialog)
    {
        _api = api;
    }

    /// <summary>Dibuka dari notifikasi: parameter "Category" = "leave" / "claim" / "other".</summary>
    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("Category", out var value) && value is string category)
        {
            IsClaimCategory = category == "claim";
            IsOtherCategory = category == "other";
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
        var pendingOtherTask = _api.GetOtherApprovalsAsync(pendingOnly: true);
        await Task.WhenAll(pendingLeavesTask, pendingClaimsTask, pendingOtherTask);
        PendingLeaveCount = pendingLeavesTask.Result.Count;
        PendingClaimCount = pendingClaimsTask.Result.Count;
        PendingOtherCount = pendingOtherTask.Result.Count;

        if (IsOtherCategory)
        {
            var others = IsPendingTab ? pendingOtherTask.Result : await _api.GetOtherApprovalsAsync(false);
            OtherItems.Clear();
            foreach (var o in others) OtherItems.Add(o);
        }
        else if (IsClaimCategory)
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
        IsOtherCategory = false;
        return LoadAsync();
    }

    [RelayCommand]
    private Task ShowClaimCategoryAsync()
    {
        if (IsClaimCategory) return Task.CompletedTask;
        IsOtherCategory = false;
        IsClaimCategory = true;
        return LoadAsync();
    }

    [RelayCommand]
    private Task ShowOtherCategoryAsync()
    {
        if (IsOtherCategory) return Task.CompletedTask;
        IsClaimCategory = false;
        IsOtherCategory = true;
        return LoadAsync();
    }

    // ---------- Lainnya (lembur, koreksi absensi, tukar shift, ...) ----------
    [RelayCommand]
    private Task OpenOtherDetailAsync(OtherApproval? item) =>
        item is null
            ? Task.CompletedTask
            : Shell.Current.GoToAsync(AppShell.Routes.OtherApprovalDetail,
                new Dictionary<string, object> { ["Id"] = item.Id });

    [RelayCommand]
    private async Task QuickApproveOtherAsync(OtherApproval? item)
    {
        if (item is null) return;

        var ok = await Dialog.ConfirmAsync($"Setujui {item.TypeName.ToLowerInvariant()}",
            $"{item.EmployeeName}\n{item.Title}?", "Setujui", "Batal");
        if (!ok) return;

        await RunAsync(async () =>
        {
            await _api.DecideOtherApprovalAsync(item.Id, approve: true, null);
            OtherItems.Remove(item);
            PendingOtherCount = OtherItems.Count;
        });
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

        var ok = await Dialog.ConfirmAsync("Setujui cuti",
            $"Setujui {request.TypeName} {request.EmployeeName}\n{request.DateRangeText}?",
            "Setujui", "Batal");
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

        var ok = await Dialog.ConfirmAsync("Setujui klaim",
            $"Setujui klaim {claim.TypeName} {claim.EmployeeName} sebesar {claim.Amount:C0}?\n\nDisarankan meninjau foto kuitansi terlebih dahulu.",
            "Setujui", "Batal");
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
        ? $"Sisa saldo {b.TypeName}: {b.Remaining} dari {b.Entitlement} hari (pengajuan ini sudah diperhitungkan)"
        : "Jenis cuti ini tidak memotong saldo.";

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

        var ok = await Dialog.ConfirmAsync("Setujui cuti",
            $"Setujui {Request.TypeName} {Request.EmployeeName} selama {Request.TotalDays} hari?",
            "Setujui", "Batal");
        if (!ok) return;

        await RunAsync(async () =>
        {
            await _api.ApproveLeaveAsync(Request.Id, string.IsNullOrWhiteSpace(Note) ? null : Note.Trim());
            await Dialog.AlertAsync("Disetujui", $"Cuti {Request.EmployeeName} telah disetujui.");
            await Shell.Current.GoToAsync("..");
        });
    }

    [RelayCommand]
    private async Task RejectAsync()
    {
        if (Request is null) return;

        if (string.IsNullOrWhiteSpace(Note) || Note.Trim().Length < 5)
        {
            await Dialog.AlertAsync("Alasan wajib diisi",
                "Tuliskan alasan penolakan (minimal 5 karakter) agar pemohon dapat menyesuaikan pengajuannya.");
            return;
        }

        var ok = await Dialog.ConfirmAsync("Tolak cuti",
            $"Tolak {Request.TypeName} {Request.EmployeeName}?", "Tolak", "Batal");
        if (!ok) return;

        await RunAsync(async () =>
        {
            await _api.RejectLeaveAsync(Request.Id, Note.Trim());
            await Dialog.AlertAsync("Ditolak", "Pengajuan telah ditolak dan pemohon akan melihat alasannya.");
            await Shell.Current.GoToAsync("..");
        });
    }
}

/// <summary>Detail persetujuan generik (lembur, koreksi absensi, dsb.) + keputusan setujui/tolak.</summary>
public partial class OtherApprovalDetailViewModel : BaseViewModel, IQueryAttributable
{
    private readonly IEssApiService _api;
    private int _id;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanDecide), nameof(IsDecided))]
    private OtherApproval? item;

    [ObservableProperty]
    private string note = string.Empty;

    public bool CanDecide => Item?.IsPending == true;
    public bool IsDecided => Item is not null && !CanDecide;

    public OtherApprovalDetailViewModel(IEssApiService api, IDialogService dialog) : base(dialog) => _api = api;

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("Id", out var value) && value is int id)
        {
            _id = id;
            _ = LoadAsync();
        }
    }

    public Task LoadAsync() => RunAsync(async () => Item = await _api.GetOtherApprovalAsync(_id));

    [RelayCommand]
    private async Task ApproveAsync()
    {
        if (Item is null) return;
        var ok = await Dialog.ConfirmAsync($"Setujui {Item.TypeName.ToLowerInvariant()}",
            $"{Item.EmployeeName}\n{Item.Title}?", "Setujui", "Batal");
        if (!ok) return;

        await RunAsync(async () =>
        {
            await _api.DecideOtherApprovalAsync(Item.Id, true, string.IsNullOrWhiteSpace(Note) ? null : Note.Trim());
            await Dialog.AlertAsync("Disetujui", "Keputusan Anda tersimpan. Pengajuan dapat berlanjut ke tahap berikutnya.");
            await Shell.Current.GoToAsync("..");
        });
    }

    [RelayCommand]
    private async Task RejectAsync()
    {
        if (Item is null) return;
        if (Note.Trim().Length < 5)
        {
            await Dialog.AlertAsync("Alasan wajib diisi", "Tuliskan alasan penolakan (minimal 5 karakter).");
            return;
        }
        var ok = await Dialog.ConfirmAsync($"Tolak {Item.TypeName.ToLowerInvariant()}",
            $"{Item.EmployeeName}\n{Item.Title}?", "Tolak", "Batal");
        if (!ok) return;

        await RunAsync(async () =>
        {
            await _api.DecideOtherApprovalAsync(Item.Id, false, Note.Trim());
            await Dialog.AlertAsync("Ditolak", "Pengajuan ditolak.");
            await Shell.Current.GoToAsync("..");
        });
    }
}
