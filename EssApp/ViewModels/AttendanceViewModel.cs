using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EssApp.Models;
using EssApp.Services;
using EssApp.Services.Face;
using Microsoft.Maui.Devices.Sensors;

namespace EssApp.ViewModels;

public partial class AttendanceViewModel : BaseViewModel
{
    private readonly IEssApiService _api;
    private readonly FaceService _faces;
    private IDispatcherTimer? _timer;

    [ObservableProperty] private string currentTime = string.Empty;
    [ObservableProperty] private string currentDate = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanClockOut), nameof(ClockInText), nameof(ClockOutText), nameof(TodayStatusText))]
    private AttendanceRecord? todayRecord;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MonthText))]
    [NotifyCanExecuteChangedFor(nameof(NextMonthCommand))]
    private DateTime selectedMonth = new(DateTime.Today.Year, DateTime.Today.Month, 1);

    [ObservableProperty] private string summaryText = string.Empty;

    public ObservableCollection<AttendanceRecord> History { get; } = new();

    public bool CanClockOut => TodayRecord?.ClockIn is not null;
    public string ClockInText => TodayRecord?.ClockInText ?? "--:--";
    public string ClockOutText => TodayRecord?.ClockOutText ?? "--:--";
    public string TodayStatusText => TodayRecord?.StatusText ?? "Not clocked in";
    public string MonthText => SelectedMonth.ToString("MMMM yyyy");

    public AttendanceViewModel(IEssApiService api, FaceService faces, IDialogService dialog) : base(dialog)
    {
        _api = api;
        _faces = faces;
        UpdateClock();
    }

    // ---------- Jam berjalan ----------
    public void StartClock()
    {
        if (_timer is null)
        {
            _timer = Application.Current!.Dispatcher.CreateTimer();
            _timer.Interval = TimeSpan.FromSeconds(1);
            _timer.Tick += (_, _) => UpdateClock();
        }
        UpdateClock();
        _timer.Start();
    }

    public void StopClock() => _timer?.Stop();

    private void UpdateClock()
    {
        var now = DateTime.Now;
        CurrentTime = now.ToString("HH:mm:ss");
        CurrentDate = now.ToString("dddd, dd MMMM yyyy");
    }

    // ---------- Data ----------
    public Task LoadAsync() => RunAsync(LoadCoreAsync);

    [RelayCommand]
    private Task RefreshAsync() => RunAsync(LoadCoreAsync);

    private async Task LoadCoreAsync()
    {
        TodayRecord = await _api.GetTodayAttendanceAsync();
        await LoadHistoryCoreAsync();
    }

    private async Task LoadHistoryCoreAsync()
    {
        var items = await _api.GetAttendanceHistoryAsync(SelectedMonth.Year, SelectedMonth.Month);

        History.Clear();
        foreach (var item in items) History.Add(item);

        var present = items.Count(i => i.ClockIn is not null);
        var late = items.Count(i => i.IsLateOrLateOut);
        SummaryText = $"Present {present} days • Late {late} times";
    }

    [RelayCommand]
    private Task PreviousMonthAsync()
    {
        SelectedMonth = SelectedMonth.AddMonths(-1);
        return RunAsync(LoadHistoryCoreAsync);
    }

    private bool CanGoNextMonth() =>
        SelectedMonth < new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);

    [RelayCommand(CanExecute = nameof(CanGoNextMonth))]
    private Task NextMonthAsync()
    {
        SelectedMonth = SelectedMonth.AddMonths(1);
        return RunAsync(LoadHistoryCoreAsync);
    }

    // ---------- Clock in / out ----------
    [RelayCommand]
    private Task ClockInAsync() => RunAsync(async () =>
    {
        var location = await GetLocationAsync();
        if (location is null &&
            !await Dialog.ConfirmAsync("Location unavailable", "Continue clock-in without location data?"))
            return;

        var evidence = await CaptureEvidenceAsync("Clock In");
        if (evidence.Cancelled) return;

        TodayRecord = await _api.ClockInAsync(ToRequest(location) with { Photo = evidence.File, Face = evidence.Face });
        await Dialog.AlertAsync("Clock-in successful",
            $"Recorded at {TodayRecord.ClockInText}{(TodayRecord.IsLate ? " (late)" : string.Empty)}.{WarningSuffix(TodayRecord)}");
        await LoadHistoryCoreAsync();
    });

    [RelayCommand]
    private Task ClockOutAsync() => RunAsync(async () =>
    {
        var location = await GetLocationAsync();
        var evidence = await CaptureEvidenceAsync("Clock Out");
        if (evidence.Cancelled) return;

        TodayRecord = await _api.ClockOutAsync(ToRequest(location) with { Photo = evidence.File, Face = evidence.Face });
        await Dialog.AlertAsync("Clock-out successful",
            $"Recorded at {TodayRecord.ClockOutText}. Work duration: {TodayRecord.WorkingHoursText}.{WarningSuffix(TodayRecord)}");
        await LoadHistoryCoreAsync();
    });

    /// <summary>
    /// Membawa akurasi dan penanda lokasi palsu apa adanya dari perangkat. Penolakan diputuskan server (kebijakan
    /// <c>ess_reject_mock_location</c>) agar percobaan tercatat dan aturannya satu sumber.
    /// </summary>
    private static string WarningSuffix(AttendanceRecord record) =>
        string.IsNullOrWhiteSpace(record.Warning) ? string.Empty : $"\n\n⚠️ {record.Warning}";

    /// <summary>
    /// Bila HR mewajibkan foto dan/atau wajah, kamera dibuka sebelum absen dikirim; batal berarti absen dibatalkan.
    /// Saat wajah diwajibkan, foto selalu ikut diunggah (server mencocokkan ulang wajah dari foto itu) dan wajah
    /// dicocokkan di perangkat terhadap template yang sudah diverifikasi HR.
    /// </summary>
    private async Task<(bool Cancelled, ReceiptFile? File, FaceMatch? Face)> CaptureEvidenceAsync(string action)
    {
        var photoRequired = await _api.IsPunchPhotoRequiredAsync();
        FaceStatus? face = null;
        try
        {
            face = await _api.GetFaceStatusAsync();
        }
        catch (InvalidOperationException)
        {
            // Server lama tanpa endpoint wajah: perlakukan sebagai tidak diwajibkan.
        }
        var faceRequired = face?.Required == true;
        if (!photoRequired && !faceRequired) return (false, null, null);

        FaceTemplate? template = null;
        if (faceRequired)
        {
            template = await _faces.GetTemplateAsync(face);
            if (template is null)
            {
                var register = await Dialog.ConfirmAsync("Face not registered",
                    face!.IsPending
                        ? "Your face registration is waiting for HR verification. Attendance will be recorded for HR review."
                        : "Attendance requires a registered face. Register now? Otherwise attendance is recorded for HR review.",
                    face.IsPending ? "OK" : "Register now", face.IsPending ? "Cancel" : "Continue");
                if (face.IsPending && !register) return (true, null, null);
                if (!face.IsPending && register)
                {
                    await Shell.Current.GoToAsync(AppShell.Routes.FaceRegistration);
                    return (true, null, null);
                }
            }
            else if (await _faces.GetEngineAsync() is null)
            {
                template = null; // model belum disertakan di build ini: foto tetap dikirim, server yang mencocokkan
            }
            else if (template.ModelVersion != FaceEngine.ModelVersion)
            {
                await Dialog.AlertAsync("Register your face again",
                    "Your registered face was made with another version of the app. Attendance is recorded for HR review; please register your face again from your profile.");
                template = null;
            }
        }

        if (!PunchPhoto.IsSupported)
        {
            await Dialog.AlertAsync("Camera unavailable", "Clocking in requires a photo, but the camera is unavailable on this device.");
            return (true, null, null);
        }

        for (var attempt = 1; ; attempt++)
        {
            ReceiptFile? photo;
            try
            {
                photo = await PunchPhoto.CaptureAsync(action);
            }
            catch (Exception ex) when (ex is PermissionException or FeatureNotSupportedException)
            {
                await Dialog.AlertAsync("Camera unavailable", "Allow camera access for this app, then try again.");
                return (true, null, null);
            }
            if (photo is null)
            {
                await Dialog.AlertAsync("Attendance cancelled", "No photo was taken, so attendance was not submitted.");
                return (true, null, null);
            }
            if (template is null) return (false, photo, null);

            string problem;
            try
            {
                var match = await _faces.MatchAsync(photo.Data, template);
                if (match.Score >= face!.MinScore) return (false, photo, match);
                if (attempt >= 3) return (false, photo, match); // biarkan server memutuskan (ditandai/ditolak)
                problem = "Your face did not match your registered face clearly enough.";
            }
            catch (InvalidOperationException ex)
            {
                if (attempt >= 3)
                {
                    await Dialog.AlertAsync("Face not recognized", $"{ex.Message}\n\nAttendance was not submitted.");
                    return (true, null, null);
                }
                problem = ex.Message;
            }

            if (!await Dialog.ConfirmAsync("Face not recognized", $"{problem}\n\nRetake the photo?", "Retake", "Cancel"))
                return (true, null, null);
        }
    }

    [RelayCommand]
    private Task OpenDetailAsync(AttendanceRecord? record) =>
        record is null
            ? Task.CompletedTask
            : Shell.Current.GoToAsync(AppShell.Routes.AttendanceDetail, new Dictionary<string, object> { ["Record"] = record });

    private static ClockRequest ToRequest(Location? location) =>
        new(location?.Latitude, location?.Longitude, DateTime.Now,
            location?.Accuracy, location?.IsFromMockProvider ?? false, DeviceIntegrity.LooksCompromised());

    private static async Task<Location?> GetLocationAsync()
    {
        try
        {
            var status = await Permissions.CheckStatusAsync<Permissions.LocationWhenInUse>();
            if (status != PermissionStatus.Granted)
                status = await Permissions.RequestAsync<Permissions.LocationWhenInUse>();
            if (status != PermissionStatus.Granted)
                return null;

            return await Geolocation.Default.GetLocationAsync(
                new GeolocationRequest(GeolocationAccuracy.Medium, TimeSpan.FromSeconds(10)));
        }
        catch
        {
            return null;
        }
    }
}
