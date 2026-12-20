using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EssApp.Models;
using EssApp.Services;
using EssApp.Services.Push;

namespace EssApp.ViewModels;

public partial class DashboardViewModel : BaseViewModel
{
    private readonly IEssApiService _api;
    private readonly IAuthService _auth;
    private string? _loadedPhotoUrl;

    [ObservableProperty] private string greeting = string.Empty;
    [ObservableProperty] private string todayDateText = DateTime.Today.ToString("ddd, dd MMM yyyy");
    [ObservableProperty] private string employeeName = string.Empty;
    [ObservableProperty] private string positionText = string.Empty;
    [ObservableProperty] private string initials = string.Empty;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasEmployeePhoto), nameof(HasNoEmployeePhoto))]
    private ImageSource? employeePhoto;

    [ObservableProperty] private string todayAttendanceText = "Checking status...";
    [ObservableProperty] private string todayAttendanceBadgeText = "Pending";
    [ObservableProperty] private string todayAttendanceState = "None"; // None | Active | Late | Completed
    [ObservableProperty] private string todayAttendanceActionText = "Clock In";

    [ObservableProperty] private int annualLeaveRemaining;
    [ObservableProperty] private int pendingLeaveCount;
    [ObservableProperty] private decimal latestNetPay;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LatestPayslipHeader))]
    private string latestPayslipPeriod = "-";

    [ObservableProperty] private bool isManager;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PendingApprovalText))]
    private int pendingApprovalCount;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasUnread), nameof(UnreadBadgeText))]
    private int unreadCount;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasAnnouncements))]
    private int announcementCount;

    public bool HasUnread => UnreadCount > 0;
    public bool HasAnnouncements => AnnouncementCount > 0;
    public bool HasEmployeePhoto => EmployeePhoto is not null;
    public bool HasNoEmployeePhoto => EmployeePhoto is null;
    public string UnreadBadgeText => UnreadCount > 9 ? "9+" : UnreadCount.ToString();

    public string LatestPayslipHeader =>
        string.IsNullOrWhiteSpace(LatestPayslipPeriod) || LatestPayslipPeriod == "-"
            ? "Latest Net Pay"
            : $"Net pay • {LatestPayslipPeriod}";

    public string PendingApprovalText => PendingApprovalCount switch
    {
        0 => "All caught up • 0 pending",
        1 => "1 request awaiting your action",
        _ => $"{PendingApprovalCount} requests awaiting your action"
    };

    public ObservableCollection<Announcement> Announcements { get; } = new();

    public DashboardViewModel(IEssApiService api, IAuthService auth, NotificationRouter router,
                              IDialogService dialog) : base(dialog)
    {
        _api = api;
        _auth = auth;
        Greeting = BuildGreeting();
        ApplyEmployee(_auth.CurrentEmployee);

        // Push masuk saat aplikasi terbuka / notifikasi dibaca → perbarui badge
        router.NotificationsChanged += async () => await RefreshUnreadAsync();
    }

    private async Task RefreshUnreadAsync()
    {
        try
        {
            UnreadCount = await _api.GetUnreadNotificationCountAsync();
        }
        catch
        {
            // abaikan (mis. sudah logout)
        }
    }

    public Task LoadAsync() => RunAsync(LoadCoreAsync);

    [RelayCommand]
    private Task RefreshAsync() => RunAsync(LoadCoreAsync);

    private async Task LoadCoreAsync()
    {
        Greeting = BuildGreeting();
        TodayDateText = DateTime.Today.ToString("ddd, dd MMM yyyy");

        var profileTask = _api.GetProfileAsync();
        var todayTask = _api.GetTodayAttendanceAsync();
        var balanceTask = _api.GetLeaveBalancesAsync();
        var leavesTask = _api.GetLeaveRequestsAsync();
        var payslipTask = _api.GetPayslipsAsync(DateTime.Today.Year);
        var newsTask = _api.GetAnnouncementsAsync();
        var unreadTask = _api.GetUnreadNotificationCountAsync();

        await Task.WhenAll(profileTask, todayTask, balanceTask, leavesTask, payslipTask, newsTask, unreadTask);
        UnreadCount = unreadTask.Result;

        var employee = profileTask.Result;
        ApplyEmployee(employee);
        await LoadEmployeePhotoAsync(employee);
        _auth.UpdateCachedEmployee(employee);

        var today = todayTask.Result;
        ApplyTodayAttendance(today);

        AnnualLeaveRemaining = balanceTask.Result.FirstOrDefault(b => b.Type == LeaveType.Annual)?.Remaining ?? 0;
        PendingLeaveCount = leavesTask.Result.Count(l => l.Status == LeaveStatus.Pending);

        var payslips = payslipTask.Result;
        if (payslips.Count == 0)
            payslips = await _api.GetPayslipsAsync(DateTime.Today.Year - 1);

        var latest = payslips.OrderByDescending(p => p.Period).FirstOrDefault();
        LatestNetPay = latest?.NetPay ?? 0;
        LatestPayslipPeriod = latest?.PeriodText ?? "-";

        Announcements.Clear();
        foreach (var item in newsTask.Result)
            Announcements.Add(item);
        AnnouncementCount = Announcements.Count;

        if (employee.IsManager)
        {
            var leaveApprovals = _api.GetApprovalsAsync(pendingOnly: true);
            var claimApprovals = _api.GetClaimApprovalsAsync(pendingOnly: true);
            var otherApprovals = _api.GetOtherApprovalsAsync(pendingOnly: true);
            await Task.WhenAll(leaveApprovals, claimApprovals, otherApprovals);
            PendingApprovalCount = leaveApprovals.Result.Count + claimApprovals.Result.Count + otherApprovals.Result.Count;
        }
        else
        {
            PendingApprovalCount = 0;
        }
    }

    private void ApplyTodayAttendance(AttendanceRecord? today)
    {
        if (today is null || today.ClockIn is null)
        {
            TodayAttendanceText = "Not clocked in yet";
            TodayAttendanceBadgeText = "Not Clocked In";
            TodayAttendanceState = "None";
            TodayAttendanceActionText = "Clock In";
        }
        else if (today.ClockOut is not null)
        {
            TodayAttendanceText = $"{today.ClockInText} – {today.ClockOutText}";
            TodayAttendanceBadgeText = "Completed";
            TodayAttendanceState = "Completed";
            TodayAttendanceActionText = "Details";
        }
        else if (today.IsLate)
        {
            TodayAttendanceText = $"Clocked in at {today.ClockInText}";
            TodayAttendanceBadgeText = "Late";
            TodayAttendanceState = "Late";
            TodayAttendanceActionText = "Clock Out";
        }
        else
        {
            TodayAttendanceText = $"Clocked in at {today.ClockInText}";
            TodayAttendanceBadgeText = "On Time";
            TodayAttendanceState = "Active";
            TodayAttendanceActionText = "Clock Out";
        }
    }

    private void ApplyEmployee(Employee? employee)
    {
        if (employee is null) return;
        EmployeeName = employee.FullName;
        PositionText = $"{employee.Position} • {employee.Department}";
        Initials = employee.Initials;
        IsManager = employee.IsManager;
    }

    private async Task LoadEmployeePhotoAsync(Employee employee)
    {
        if (string.Equals(_loadedPhotoUrl, employee.PhotoUrl, StringComparison.Ordinal) && EmployeePhoto is not null)
            return;

        var data = await _api.GetEmployeePhotoAsync(employee.PhotoUrl);
        _loadedPhotoUrl = employee.PhotoUrl;
        EmployeePhoto = data is { Length: > 0 }
            ? ImageSource.FromStream(() => new MemoryStream(data))
            : null;
    }

    private static string BuildGreeting() => DateTime.Now.Hour switch
    {
        < 11 => "Good morning,",
        < 15 => "Good afternoon,",
        < 18 => "Good evening,",
        _ => "Good evening,"
    };

    [RelayCommand]
    private Task GoToAttendanceAsync() => Shell.Current.GoToAsync(AppShell.Routes.Attendance);

    [RelayCommand]
    private Task GoToLeaveAsync() => Shell.Current.GoToAsync(AppShell.Routes.Leave);

    [RelayCommand]
    private async Task RequestLeaveAsync()
    {
        await Shell.Current.GoToAsync(AppShell.Routes.Leave);
        await Shell.Current.GoToAsync(AppShell.Routes.NewLeave);
    }

    [RelayCommand]
    private Task GoToApprovalsAsync() => Shell.Current.GoToAsync(AppShell.Routes.Approvals);

    [RelayCommand]
    private Task OpenNotificationsAsync() => Shell.Current.GoToAsync(AppShell.Routes.Notifications);

    [RelayCommand]
    private Task GoToProfileAsync() => Shell.Current.GoToAsync("//profile");

    [RelayCommand]
    private Task GoToClaimsAsync() => Shell.Current.GoToAsync(AppShell.Routes.Claims);

    [RelayCommand]
    private Task GoToGoalsAsync() => Shell.Current.GoToAsync(AppShell.Routes.Goals);

    [RelayCommand]
    private Task GoToFeedbackAsync() => Shell.Current.GoToAsync(AppShell.Routes.Feedback);

    [RelayCommand]
    private Task GoToScheduleAsync() => Shell.Current.GoToAsync(AppShell.Routes.Schedule);

    [RelayCommand]
    private Task GoToShiftSwapsAsync() => Shell.Current.GoToAsync(AppShell.Routes.ShiftSwaps);

    [RelayCommand]
    private Task GoToSubordinatesAsync() => Shell.Current.GoToAsync(AppShell.Routes.Subordinates);

    [RelayCommand]
    private Task GoToWhoIsAwayAsync() => Shell.Current.GoToAsync(AppShell.Routes.WhoIsAway);

    [RelayCommand]
    private Task OpenAnnouncementAsync(Announcement? announcement) =>
        announcement is null
            ? Task.CompletedTask
            : Shell.Current.GoToAsync(AppShell.Routes.AnnouncementDetail,
                new Dictionary<string, object> { ["Announcement"] = announcement });

    [RelayCommand]
    private async Task AcknowledgeAsync(Announcement? announcement)
    {
        if (announcement is null) return;
        await RunAsync(async () =>
        {
            await _api.AcknowledgeAnnouncementAsync(announcement.Id);
            announcement.Acknowledged = true;
            var index = Announcements.IndexOf(announcement);
            if (index >= 0) Announcements[index] = announcement; // paksa tampilan memuat ulang
        });
    }

    [RelayCommand]
    private Task GoToOvertimeAsync() => Shell.Current.GoToAsync(AppShell.Routes.Overtime);

    [RelayCommand]
    private Task GoToCorrectionsAsync() => Shell.Current.GoToAsync(AppShell.Routes.Corrections);

    [RelayCommand]
    private Task GoToPayslipAsync() => Shell.Current.GoToAsync(AppShell.Routes.Payslip);
}
