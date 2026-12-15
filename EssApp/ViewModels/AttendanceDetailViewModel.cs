using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EssApp.Models;
using EssApp.Services;

namespace EssApp.ViewModels;

public partial class AttendanceDetailViewModel : BaseViewModel, IQueryAttributable
{
    private readonly IEssApiService _api;
    private readonly IAuthService _auth;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DateText), nameof(ShiftText), nameof(HasShift), nameof(ClockInText), nameof(ClockOutText), nameof(WorkingHoursText), nameof(StatusText), nameof(HasLogs))]
    private AttendanceRecord? record;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AccuracyText), nameof(HasCoordinates), nameof(SelectedPunchTitle))]
    private AttendancePunchLog? selectedPunch;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPunchPhoto), nameof(HasNoPunchPhoto), nameof(PinPhoto), nameof(HasPinPhoto), nameof(HasNoPinPhoto))]
    private ImageSource? punchPhoto;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PinPhoto), nameof(HasPinPhoto), nameof(HasNoPinPhoto))]
    private ImageSource? profilePhoto;

    [ObservableProperty] private string employeeName = string.Empty;
    [ObservableProperty] private string employeeInitials = string.Empty;

    public ObservableCollection<AttendancePunchLog> Punches { get; } = new();

    public string DateText => Record?.Date.ToString("ddd, dd MMM yyyy") ?? string.Empty;
    public bool HasShift => Record?.HasShift ?? false;
    public string ShiftText => Record?.ShiftText ?? string.Empty;
    public string ClockInText => Record?.ClockInText ?? "--:--";
    public string ClockOutText => Record?.ClockOutText ?? "--:--";
    public string WorkingHoursText => Record?.WorkingHoursText ?? "-";
    public string StatusText => Record?.StatusText ?? string.Empty;
    public bool HasLogs => Punches.Count > 0;

    public string AccuracyText => SelectedPunch?.AccuracyText ?? "Location not recorded";
    public bool HasCoordinates => SelectedPunch?.HasCoordinates ?? false;
    public string SelectedPunchTitle => SelectedPunch is null ? "Attendance" : SelectedPunch.TypeLabel;
    public bool HasPunchPhoto => PunchPhoto is not null;
    public bool HasNoPunchPhoto => PunchPhoto is null;
    public ImageSource? PinPhoto => PunchPhoto ?? ProfilePhoto;
    public bool HasPinPhoto => PinPhoto is not null;
    public bool HasNoPinPhoto => PinPhoto is null;

    public event Action<AttendancePunchLog?>? MapTargetChanged;

    public AttendanceDetailViewModel(IEssApiService api, IAuthService auth, IDialogService dialog) : base(dialog)
    {
        _api = api;
        _auth = auth;
        var emp = auth.CurrentEmployee;
        EmployeeName = emp?.FullName ?? string.Empty;
        EmployeeInitials = emp?.Initials ?? "E";
    }

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("Record", out var val) && val is AttendanceRecord rec)
        {
            Record = rec;
            Punches.Clear();
            foreach (var p in rec.Punches)
                Punches.Add(p);

            OnPropertyChanged(nameof(HasLogs));

            // Default to first punch with coordinates (or first punch overall)
            var initial = rec.Punches.FirstOrDefault(p => p.HasCoordinates)
                          ?? rec.Punches.FirstOrDefault();
            _ = LoadProfilePhotoAsync();
            _ = SelectPunchAsync(initial);
        }
    }

    [RelayCommand]
    private Task SelectPunchAsync(AttendancePunchLog? punch)
    {
        SelectedPunch = punch;
        MapTargetChanged?.Invoke(punch);
        return LoadPunchPhotoAsync(punch);
    }

    private async Task LoadProfilePhotoAsync()
    {
        ProfilePhoto = null;
        var url = _auth.CurrentEmployee?.PhotoUrl;
        if (string.IsNullOrWhiteSpace(url)) return;
        ProfilePhoto = await DownloadPhotoAsync(url);
    }

    private async Task LoadPunchPhotoAsync(AttendancePunchLog? punch)
    {
        PunchPhoto = null;
        if (string.IsNullOrWhiteSpace(punch?.PhotoUrl)) return;
        PunchPhoto = await DownloadPhotoAsync(punch.PhotoUrl);
    }

    private async Task<ImageSource?> DownloadPhotoAsync(string url)
    {
        try
        {
            var data = await _api.GetEmployeePhotoAsync(url);
            if (data is { Length: > 0 })
                return ImageSource.FromStream(() => new MemoryStream(data));
        }
        catch
        {
            // Keep fallback if photo download fails.
        }
        return null;
    }
}
