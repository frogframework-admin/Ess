using EssApp.Views;

namespace EssApp;

public partial class AppShell : Shell
{
    public static class Routes
    {
        public const string Login = "//login";
        public const string Dashboard = "//dashboard";
        public const string Attendance = "//attendance";
        public const string Leave = "//leave";
        public const string Payslip = "//payslip";
        public const string NewLeave = "newleave";
        public const string PayslipDetail = "payslipdetail";
        public const string Approvals = "approvals";
        public const string ApprovalDetail = "approvaldetail";
        public const string Claims = "claims";
        public const string NewClaim = "newclaim";
        public const string ClaimDetail = "claimdetail";
        public const string Notifications = "notifications";
        public const string Overtime = "overtime";
        public const string NewOvertime = "newovertime";
        public const string Corrections = "corrections";
        public const string NewCorrection = "newcorrection";
    }

    public AppShell()
    {
        InitializeComponent();

        // Halaman detail (push di atas tab)
        Routing.RegisterRoute(Routes.NewLeave, typeof(LeaveRequestPage));
        Routing.RegisterRoute(Routes.PayslipDetail, typeof(PayslipDetailPage));
        Routing.RegisterRoute(Routes.Approvals, typeof(ApprovalListPage));
        Routing.RegisterRoute(Routes.ApprovalDetail, typeof(ApprovalDetailPage));
        Routing.RegisterRoute(Routes.Claims, typeof(ClaimListPage));
        Routing.RegisterRoute(Routes.NewClaim, typeof(NewClaimPage));
        Routing.RegisterRoute(Routes.ClaimDetail, typeof(ClaimDetailPage));
        Routing.RegisterRoute(Routes.Notifications, typeof(NotificationsPage));
        Routing.RegisterRoute(Routes.Overtime, typeof(OvertimeListPage));
        Routing.RegisterRoute(Routes.NewOvertime, typeof(NewOvertimePage));
        Routing.RegisterRoute(Routes.Corrections, typeof(CorrectionListPage));
        Routing.RegisterRoute(Routes.NewCorrection, typeof(NewCorrectionPage));
    }
}
