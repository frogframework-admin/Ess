using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EssApp.Models;
using EssApp.Services;
using Microsoft.Maui.Devices.Sensors;

namespace EssApp.ViewModels;

public partial class AttendanceViewModel : BaseViewModel
{
    private readonly IEssApiService _api;
    private IDispatcherTimer? _timer;

    [ObservableProperty] private string currentTime = string.Empty;
    [ObservableProperty] private string currentDate = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanClockIn), nameof(CanClockOut), nameof(IsDoneToday),
                              nameof(ClockInText), nameof(ClockOutText), nameof(TodayStatusText))]
    private AttendanceRecord? todayRecord;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MonthText))]
    [NotifyCanExecuteChangedFor(nameof(NextMonthCommand))]
    private DateTime selectedMonth = new(DateTime.Today.Year, DateTime.Today.Month, 1);

    [ObservableProperty] private string summaryText = string.Empty;

    public ObservableCollection<AttendanceRecord> History { get; } = new();

    public bool CanClockIn => TodayRecord?.ClockIn is null;
    public bool CanClockOut => TodayRecord?.ClockIn is not null && TodayRecord.ClockOut is null;
    public bool IsDoneToday => TodayRecord?.ClockOut is not null;
    public string ClockInText => TodayRecord?.ClockInText ?? "--:--";
    public string ClockOutText => TodayRecord?.ClockOutText ?? "--:--";
    public string TodayStatusText => TodayRecord?.StatusText ?? "Not clocked in";
    public string MonthText => SelectedMonth.ToString("MMMM yyyy");

    public AttendanceViewModel(IEssApiService api, IDialogService dialog) : base(dialog)
    {
        _api = api;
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
        var late = items.Count(i => i.IsLate);
        SummaryText = $"Present {present} day(s) • Late {late} time(s)";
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

        TodayRecord = await _api.ClockInAsync(new ClockRequest(location?.Latitude, location?.Longitude, DateTime.Now));
        await Dialog.AlertAsync("Clock-in successful",
            $"Recorded at {TodayRecord.ClockInText}{(TodayRecord.IsLate ? " (late)" : string.Empty)}.");
        await LoadHistoryCoreAsync();
    });

    [RelayCommand]
    private Task ClockOutAsync() => RunAsync(async () =>
    {
        if (!await Dialog.ConfirmAsync("Clock-out", "End your workday today?"))
            return;

        var location = await GetLocationAsync();
        TodayRecord = await _api.ClockOutAsync(new ClockRequest(location?.Latitude, location?.Longitude, DateTime.Now));
        await Dialog.AlertAsync("Clock-out successful",
            $"Recorded at {TodayRecord.ClockOutText}. Working duration {TodayRecord.WorkingHoursText}.");
        await LoadHistoryCoreAsync();
    });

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
