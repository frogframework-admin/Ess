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

    [ObservableProperty] private string greeting = string.Empty;
    [ObservableProperty] private string employeeName = string.Empty;
    [ObservableProperty] private string positionText = string.Empty;
    [ObservableProperty] private string initials = string.Empty;
    [ObservableProperty] private string todayAttendanceText = "-";
    [ObservableProperty] private int annualLeaveRemaining;
    [ObservableProperty] private int pendingLeaveCount;
    [ObservableProperty] private decimal latestNetPay;
    [ObservableProperty] private string latestPayslipPeriod = "-";
    [ObservableProperty] private bool isManager;
    [ObservableProperty] private int pendingApprovalCount;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasUnread), nameof(UnreadBadgeText))]
    private int unreadCount;

    public bool HasUnread => UnreadCount > 0;
    public string UnreadBadgeText => UnreadCount > 9 ? "9+" : UnreadCount.ToString();

    public ObservableCollection<Announcement> Announcements { get; } = new();

    public DashboardViewModel(IEssApiService api, IAuthService auth, NotificationRouter router,
                              IDialogService dialog) : base(dialog)
    {
        _api = api;
        _auth = auth;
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
        _auth.UpdateCachedEmployee(employee);

        var today = todayTask.Result;
        TodayAttendanceText = today switch
        {
            null => "Not clocked in",
            { ClockOut: not null } => $"Done • {today.ClockInText} – {today.ClockOutText}",
            _ => $"Clocked in {today.ClockInText}{(today.IsLate ? " (late)" : string.Empty)}"
        };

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

        if (employee.IsManager)
        {
            var leaveApprovals = _api.GetApprovalsAsync(pendingOnly: true);
            var claimApprovals = _api.GetClaimApprovalsAsync(pendingOnly: true);
            await Task.WhenAll(leaveApprovals, claimApprovals);
            PendingApprovalCount = leaveApprovals.Result.Count + claimApprovals.Result.Count;
        }
        else
        {
            PendingApprovalCount = 0;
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

    private static string BuildGreeting() => DateTime.Now.Hour switch
    {
        < 12 => "Good morning,",
        < 17 => "Good afternoon,",
        _ => "Good evening,"
    };

    [RelayCommand]
    private Task GoToAttendanceAsync() => Shell.Current.GoToAsync(AppShell.Routes.Attendance);

    [RelayCommand]
    private Task GoToLeaveAsync() => Shell.Current.GoToAsync(AppShell.Routes.Leave);

    [RelayCommand]
    private Task RequestLeaveAsync() =>
        Shell.Current.GoToAsync($"{AppShell.Routes.Leave}/{AppShell.Routes.NewLeave}");

    [RelayCommand]
    private Task GoToApprovalsAsync() => Shell.Current.GoToAsync(AppShell.Routes.Approvals);

    [RelayCommand]
    private Task OpenNotificationsAsync() => Shell.Current.GoToAsync(AppShell.Routes.Notifications);

    [RelayCommand]
    private Task GoToClaimsAsync() => Shell.Current.GoToAsync(AppShell.Routes.Claims);

    [RelayCommand]
    private Task GoToOvertimeAsync() => Shell.Current.GoToAsync(AppShell.Routes.Overtime);

    [RelayCommand]
    private Task GoToCorrectionsAsync() => Shell.Current.GoToAsync(AppShell.Routes.Corrections);

    [RelayCommand]
    private Task GoToPayslipAsync() => Shell.Current.GoToAsync(AppShell.Routes.Payslip);
}
