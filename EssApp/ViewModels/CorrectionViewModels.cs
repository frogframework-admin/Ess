using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EssApp.Models;
using EssApp.Services;

namespace EssApp.ViewModels;

public partial class CorrectionListViewModel : BaseViewModel
{
    private readonly IEssApiService _api;

    public ObservableCollection<AttendanceCorrection> Requests { get; } = new();

    public CorrectionListViewModel(IEssApiService api, IDialogService dialog) : base(dialog) => _api = api;

    public Task LoadAsync() => RunAsync(LoadCoreAsync);

    [RelayCommand]
    private Task RefreshAsync() => RunAsync(LoadCoreAsync);

    private async Task LoadCoreAsync()
    {
        var items = await _api.GetCorrectionsAsync();
        Requests.Clear();
        foreach (var r in items) Requests.Add(r);
    }

    [RelayCommand]
    private Task NewRequestAsync() => Shell.Current.GoToAsync(AppShell.Routes.NewCorrection);

    [RelayCommand]
    private async Task CancelRequestAsync(AttendanceCorrection? request)
    {
        if (request is null) return;
        var ok = await Dialog.ConfirmAsync("Cancel request",
            $"Cancel the correction for {request.Date:dd MMM yyyy}?", "Cancel", "No");
        if (!ok) return;

        await RunAsync(async () =>
        {
            await _api.CancelCorrectionAsync(request.Id);
            await LoadCoreAsync();
        });
    }
}

public partial class NewCorrectionViewModel : BaseViewModel
{
    private readonly IEssApiService _api;

    public DateTime MaxDate => DateTime.Today;
    public DateTime MinDate => DateTime.Today.AddDays(-60);

    public IReadOnlyList<CorrectionTypeOption> Types { get; } =
        Enum.GetValues<CorrectionType>().Select(t => new CorrectionTypeOption(t, t.ToDisplayName())).ToList();

    [ObservableProperty] private DateTime? date = DateTime.Today;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowCheckIn), nameof(ShowCheckOut))]
    private CorrectionTypeOption? selectedType;

    // TimePicker.Time bertipe nullable di .NET MAUI 10 (sama seperti DatePicker)
    [ObservableProperty] private TimeSpan? checkIn = new(8, 0, 0);
    [ObservableProperty] private TimeSpan? checkOut = new(17, 0, 0);
    [ObservableProperty] private string reason = string.Empty;

    private const int MaxAttachmentBytes = 5 * 1024 * 1024;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasAttachment), nameof(HasNoAttachment), nameof(AttachmentText))]
    private ReceiptFile? attachment;

    public bool HasAttachment => Attachment is not null;
    public bool HasNoAttachment => Attachment is null;
    public string AttachmentText => Attachment is { } a ? $"{a.FileName} ({a.SizeText})" : string.Empty;

    [RelayCommand]
    private Task PickPhotoAsync() => PickAttachmentAsync(() =>
        MediaPicker.Default.PickPhotoAsync(new MediaPickerOptions { Title = "Choose attachment photo" }));

    [RelayCommand]
    private Task PickPdfAsync() => PickAttachmentAsync(() =>
        FilePicker.Default.PickAsync(new PickOptions { PickerTitle = "Choose attachment (PDF)", FileTypes = FilePickerFileType.Pdf }));

    [RelayCommand]
    private void RemoveAttachment() => Attachment = null;

    private async Task PickAttachmentAsync(Func<Task<FileResult?>> picker)
    {
        try
        {
            var file = await picker();
            if (file is null) return;

            await using var stream = await file.OpenReadAsync();
            using var ms = new MemoryStream();
            await stream.CopyToAsync(ms);
            if (ms.Length > MaxAttachmentBytes)
            {
                await Dialog.AlertAsync("File too large", "The attachment must not exceed 5 MB.");
                return;
            }

            var contentType = !string.IsNullOrWhiteSpace(file.ContentType)
                ? file.ContentType
                : Path.GetExtension(file.FileName).ToLowerInvariant() switch
                {
                    ".pdf" => "application/pdf",
                    ".png" => "image/png",
                    _ => "image/jpeg"
                };
            Attachment = new ReceiptFile(file.FileName, contentType, ms.ToArray());
        }
        catch (FeatureNotSupportedException)
        {
            await Dialog.AlertAsync("Not supported", "This feature is unavailable on your device.");
        }
        catch (PermissionException)
        {
            await Dialog.AlertAsync("Permission denied", "The app does not have permission to access files.");
        }
        catch (Exception ex)
        {
            await Dialog.AlertAsync("Failed to load file", ex.Message);
        }
    }

    public bool ShowCheckIn => SelectedType?.Type.NeedsCheckIn() ?? false;
    public bool ShowCheckOut => SelectedType?.Type.NeedsCheckOut() ?? false;

    public NewCorrectionViewModel(IEssApiService api, IDialogService dialog) : base(dialog)
    {
        _api = api;
        selectedType = Types[2]; // Lupa absen masuk & pulang
    }

    [RelayCommand]
    private async Task SubmitAsync()
    {
        if (Date is not { } d || d.Date > DateTime.Today)
        {
            await Dialog.AlertAsync("Validation", "Select an attendance date (cannot be in the future).");
            return;
        }
        if (SelectedType is null)
        {
            await Dialog.AlertAsync("Validation", "Select a correction type.");
            return;
        }
        var type = SelectedType.Type;
        if (type.NeedsCheckIn() && CheckIn is null)
        {
            await Dialog.AlertAsync("Validation", "Enter the correct clock-in time.");
            return;
        }
        if (type.NeedsCheckOut() && CheckOut is null)
        {
            await Dialog.AlertAsync("Validation", "Enter the correct clock-out time.");
            return;
        }
        if (type.NeedsCheckIn() && type.NeedsCheckOut() && CheckOut <= CheckIn)
        {
            await Dialog.AlertAsync("Validation", "Clock-out time must be after clock-in time.");
            return;
        }
        if (Reason.Trim().Length < 5)
        {
            await Dialog.AlertAsync("Validation", "Reason must be at least 5 characters.");
            return;
        }

        await RunAsync(async () =>
        {
            await _api.SubmitCorrectionAsync(new NewCorrectionRequest(
                d.Date, type,
                type.NeedsCheckIn() ? CheckIn : null,
                type.NeedsCheckOut() ? CheckOut : null,
                Reason.Trim(),
                Attachment));
            await Dialog.AlertAsync("Request submitted", "Your attendance correction is awaiting approval.");
            Reason = string.Empty;
            await Shell.Current.GoToAsync("..");
        });
    }
}
