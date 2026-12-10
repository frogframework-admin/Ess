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
            $"Cancel attendance correction on {request.Date:dd MMM yyyy}?", "Cancel Request", "No");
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
            await Dialog.AlertAsync("Validation", "Please select an attendance date (cannot be in the future).");
            return;
        }
        if (SelectedType is null)
        {
            await Dialog.AlertAsync("Validation", "Please select a correction type.");
            return;
        }
        var type = SelectedType.Type;
        if (type.NeedsCheckIn() && CheckIn is null)
        {
            await Dialog.AlertAsync("Validation", "Please enter the correct clock-in time.");
            return;
        }
        if (type.NeedsCheckOut() && CheckOut is null)
        {
            await Dialog.AlertAsync("Validation", "Please enter the correct clock-out time.");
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
                Reason.Trim()));
            await Dialog.AlertAsync("Request submitted", "Your attendance correction is awaiting approval.");
            Reason = string.Empty;
            await Shell.Current.GoToAsync("..");
        });
    }
}
