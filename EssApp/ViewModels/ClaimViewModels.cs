using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EssApp.Models;
using EssApp.Services;

namespace EssApp.ViewModels;

/// <summary>Daftar klaim milik karyawan + sisa plafon.</summary>
public partial class ClaimListViewModel : BaseViewModel
{
    private readonly IEssApiService _api;

    public ObservableCollection<ClaimLimit> Limits { get; } = new();
    public ObservableCollection<Claim> Claims { get; } = new();

    public ClaimListViewModel(IEssApiService api, IDialogService dialog) : base(dialog)
    {
        _api = api;
    }

    public Task LoadAsync() => RunAsync(LoadCoreAsync);

    [RelayCommand]
    private Task RefreshAsync() => RunAsync(LoadCoreAsync);

    private async Task LoadCoreAsync()
    {
        var limitTask = _api.GetClaimLimitsAsync();
        var claimTask = _api.GetClaimsAsync();
        await Task.WhenAll(limitTask, claimTask);

        Limits.Clear();
        foreach (var l in limitTask.Result) Limits.Add(l);

        Claims.Clear();
        foreach (var c in claimTask.Result) Claims.Add(c);
    }

    [RelayCommand]
    private Task NewClaimAsync() => Shell.Current.GoToAsync(AppShell.Routes.NewClaim);

    [RelayCommand]
    private Task OpenDetailAsync(Claim? claim) =>
        claim is null
            ? Task.CompletedTask
            : Shell.Current.GoToAsync(AppShell.Routes.ClaimDetail,
                new Dictionary<string, object> { ["Id"] = claim.Id });
}

/// <summary>Form pengajuan klaim dengan lampiran foto/PDF.</summary>
public partial class NewClaimViewModel : BaseViewModel
{
    private const int MaxReceiptBytes = 5 * 1024 * 1024;
    private readonly IEssApiService _api;
    private IReadOnlyList<ClaimLimit> _limits = Array.Empty<ClaimLimit>();

    public ObservableCollection<ClaimTypeOption> ClaimTypes { get; } = new();

    public DateTime MinDate => DateTime.Today.AddDays(-90);
    public DateTime MaxDate => DateTime.Today;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LimitInfo))]
    private ClaimTypeOption? selectedType;

    [ObservableProperty]
    private DateTime? expenseDate = DateTime.Today;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Amount), nameof(AmountPreview))]
    private string amountText = string.Empty;

    [ObservableProperty]
    private string description = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasReceipt), nameof(HasNoReceipt), nameof(IsReceiptPdf), nameof(IsReceiptImage))]
    private ReceiptFile? receipt;

    [ObservableProperty]
    private ImageSource? receiptPreview;

    public decimal Amount =>
        decimal.TryParse(new string(AmountText.Where(char.IsDigit).ToArray()),
                         NumberStyles.None, CultureInfo.InvariantCulture, out var v) ? v : 0m;

    public string AmountPreview => Amount > 0 ? Amount.ToString("C0") : string.Empty;

    public bool HasReceipt => Receipt is not null;
    public bool HasNoReceipt => Receipt is null;
    public bool IsReceiptPdf => Receipt?.IsPdf == true;
    public bool IsReceiptImage => Receipt is { IsPdf: false };

    public string LimitInfo
    {
        get
        {
            if (SelectedType is null) return string.Empty;
            var limit = _limits.FirstOrDefault(l => l.Type == SelectedType.Type);
            return limit is null
                ? "No annual limit — subject to company policy."
                : $"Remaining annual limit for {DateTime.Today.Year}: {limit.Remaining:C0} of {limit.AnnualLimit:C0}";
        }
    }

    public NewClaimViewModel(IEssApiService api, IDialogService dialog) : base(dialog)
    {
        _api = api;
    }

    partial void OnReceiptChanged(ReceiptFile? value)
    {
        ReceiptPreview = value is { IsPdf: false } r
            ? ImageSource.FromStream(() => new MemoryStream(r.Data))
            : null;
    }

    public Task InitializeAsync() => RunAsync(async () =>
    {
        var typesTask = _api.GetClaimTypesAsync();
        var limitsTask = _api.GetClaimLimitsAsync();
        await Task.WhenAll(typesTask, limitsTask);

        _limits = limitsTask.Result;
        var previousName = SelectedType?.Name;

        ClaimTypes.Clear();
        foreach (var t in typesTask.Result) ClaimTypes.Add(t);

        SelectedType = ClaimTypes.FirstOrDefault(t => string.Equals(t.Name, previousName, StringComparison.OrdinalIgnoreCase))
                       ?? ClaimTypes.FirstOrDefault();
        OnPropertyChanged(nameof(LimitInfo));
    });

    // ---------- Lampiran ----------
    [RelayCommand]
    private Task TakePhotoAsync() => PickReceiptAsync(async () =>
    {
        if (!MediaPicker.Default.IsCaptureSupported)
        {
            await Dialog.AlertAsync("Camera unavailable", "This device does not support photo capture.");
            return null;
        }

        var status = await Permissions.RequestAsync<Permissions.Camera>();
        if (status != PermissionStatus.Granted)
        {
            await Dialog.AlertAsync("Camera permission denied", "Enable camera permission in Settings to photograph the receipt.");
            return null;
        }

        return await MediaPicker.Default.CapturePhotoAsync(new MediaPickerOptions { Title = "Receipt photo" });
    });

    [RelayCommand]
    private Task PickPhotoAsync() => PickReceiptAsync(() =>
        MediaPicker.Default.PickPhotoAsync(new MediaPickerOptions { Title = "Choose receipt photo" }));

    [RelayCommand]
    private Task PickPdfAsync() => PickReceiptAsync(() =>
        FilePicker.Default.PickAsync(new PickOptions
        {
            PickerTitle = "Choose proof (PDF)",
            FileTypes = FilePickerFileType.Pdf
        }));

    [RelayCommand]
    private void RemoveReceipt() => Receipt = null;

    private async Task PickReceiptAsync(Func<Task<FileResult?>> picker)
    {
        try
        {
            var file = await picker();
            if (file is null) return;

            await using var stream = await file.OpenReadAsync();
            using var ms = new MemoryStream();
            await stream.CopyToAsync(ms);

            if (ms.Length > MaxReceiptBytes)
            {
                await Dialog.AlertAsync("File too large", "The proof file must not exceed 5 MB.");
                return;
            }

            var contentType = string.IsNullOrWhiteSpace(file.ContentType)
                ? GuessContentType(file.FileName)
                : file.ContentType;

            Receipt = new ReceiptFile(file.FileName, contentType, ms.ToArray());
        }
        catch (FeatureNotSupportedException)
        {
            await Dialog.AlertAsync("Not supported", "This feature is unavailable on your device.");
        }
        catch (PermissionException)
        {
            await Dialog.AlertAsync("Permission denied", "The app does not have permission to access files or the camera.");
        }
        catch (Exception ex)
        {
            await Dialog.AlertAsync("Failed to load file", ex.Message);
        }
    }

    private static string GuessContentType(string fileName) =>
        Path.GetExtension(fileName).ToLowerInvariant() switch
        {
            ".pdf" => "application/pdf",
            ".png" => "image/png",
            ".heic" => "image/heic",
            _ => "image/jpeg"
        };

    // ---------- Kirim ----------
    [RelayCommand]
    private async Task SubmitAsync()
    {
        string? error = null;
        if (SelectedType is null) error = "Select a claim type.";
        else if (ExpenseDate is null) error = "Enter the transaction date.";
        else if (Amount <= 0) error = "Enter the claim amount.";
        else if (Description.Trim().Length < 5) error = "Description must be at least 5 characters.";
        else if (Receipt is null) error = "Attach a receipt photo or PDF proof.";

        if (error is not null)
        {
            await Dialog.AlertAsync("Validation", error);
            return;
        }

        var limit = _limits.FirstOrDefault(l => l.Type == SelectedType!.Type);
        if (limit is not null && Amount > limit.Remaining)
        {
            await Dialog.AlertAsync("Limit exceeded",
                $"The amount exceeds the remaining {limit.TypeName} limit ({limit.Remaining:C0}).");
            return;
        }

        await RunAsync(async () =>
        {
            await _api.SubmitClaimAsync(
                new NewClaimRequest(SelectedType!.Type, ExpenseDate!.Value, Amount, Description.Trim(), SelectedType!.BackendName),
                Receipt!);

            await Dialog.AlertAsync("Claim submitted",
                $"Claim {Amount:C0} is awaiting manager approval. Approved claims are paid with salary.");
            await Shell.Current.GoToAsync("..");
        });
    }
}

/// <summary>Detail klaim — dipakai pemohon (lihat/batalkan) dan atasan (setujui/tolak).</summary>
public partial class ClaimDetailViewModel : BaseViewModel, IQueryAttributable
{
    private readonly IEssApiService _api;
    private readonly IAuthService _auth;
    private int _claimId;
    private byte[]? _receiptData;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsOwner), nameof(IsApprover), nameof(CanCancel), nameof(ShowEmployee))]
    private Claim? claim;

    [ObservableProperty]
    private ImageSource? receiptImage;

    [ObservableProperty]
    private string note = string.Empty;

    public bool IsOwner => Claim is not null && Claim.EmployeeId == _auth.CurrentEmployee?.Id;
    public bool ShowEmployee => Claim is not null && !IsOwner;
    public bool CanCancel => IsOwner && Claim?.IsPending == true;
    public bool IsApprover => Claim is not null && !IsOwner && Claim.IsPending
                              && _auth.CurrentEmployee?.IsManager == true;

    public ClaimDetailViewModel(IEssApiService api, IAuthService auth, IDialogService dialog) : base(dialog)
    {
        _api = api;
        _auth = auth;
    }

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("Id", out var value) && value is int id)
        {
            _claimId = id;
            _ = LoadAsync();
        }
    }

    public Task LoadAsync() => RunAsync(async () =>
    {
        Claim = await _api.GetClaimAsync(_claimId);
        _receiptData = await _api.GetClaimReceiptAsync(_claimId);

        var data = _receiptData;
        ReceiptImage = Claim.IsReceiptPdf ? null : ImageSource.FromStream(() => new MemoryStream(data));
    });

    /// <summary>Buka bukti dengan aplikasi bawaan (viewer PDF / galeri) untuk zoom.</summary>
    [RelayCommand]
    private async Task OpenReceiptAsync()
    {
        if (Claim is null || _receiptData is null) return;

        var ext = Claim.IsReceiptPdf ? ".pdf" : Path.GetExtension(Claim.ReceiptFileName);
        if (string.IsNullOrEmpty(ext)) ext = ".jpg";

        var path = Path.Combine(FileSystem.CacheDirectory, $"klaim_{Claim.Id}{ext}");
        await File.WriteAllBytesAsync(path, _receiptData);

        await Launcher.Default.OpenAsync(new OpenFileRequest
        {
            Title = $"Claim receipt #{Claim.Id}",
            File = new ReadOnlyFile(path, Claim.ReceiptContentType)
        });
    }

    [RelayCommand]
    private async Task CancelClaimAsync()
    {
        if (Claim is null) return;
        if (!await Dialog.ConfirmAsync("Cancel claim", $"Cancel claim {Claim.Amount:C0}?", "Cancel", "No"))
            return;

        await RunAsync(async () =>
        {
            await _api.CancelClaimAsync(Claim.Id);
            await Shell.Current.GoToAsync("..");
        });
    }

    [RelayCommand]
    private async Task ApproveAsync()
    {
        if (Claim is null) return;
        if (!await Dialog.ConfirmAsync("Approve claim",
                $"Approve {Claim.EmployeeName}'s {Claim.TypeName} claim for {Claim.Amount:C0}?", "Approve", "Cancel"))
            return;

        await RunAsync(async () =>
        {
            await _api.ApproveClaimAsync(Claim.Id, string.IsNullOrWhiteSpace(Note) ? null : Note.Trim());
            await Dialog.AlertAsync("Approved", "The claim was approved and forwarded to the next step.");
            await Shell.Current.GoToAsync("..");
        });
    }

    [RelayCommand]
    private async Task RejectAsync()
    {
        if (Claim is null) return;
        if (Note.Trim().Length < 5)
        {
            await Dialog.AlertAsync("Reason required", "Enter a rejection reason (at least 5 characters).");
            return;
        }
        if (!await Dialog.ConfirmAsync("Reject claim", $"Reject {Claim.EmployeeName}'s claim?", "Reject", "Cancel"))
            return;

        await RunAsync(async () =>
        {
            await _api.RejectClaimAsync(Claim.Id, Note.Trim());
            await Dialog.AlertAsync("Rejected", "The claim was rejected and the requester will see the reason.");
            await Shell.Current.GoToAsync("..");
        });
    }
}
