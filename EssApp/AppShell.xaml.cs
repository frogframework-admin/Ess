using EssApp.Views;

namespace EssApp;

public partial class AppShell : Shell
{
    public static class Routes
    {
        public const string Login = "//login";
        public const string Dashboard = "//dashboard";
        public const string Attendance = "attendance";
        public const string Leave = "leave";
        public const string Payslip = "payslip";
        public const string Request = "//request";
        public const string NewLeave = "newleave";
        public const string PayslipDetail = "payslipdetail";
        public const string Approvals = "approvals";
        public const string ApprovalDetail = "approvaldetail";
        public const string Claims = "claims";
        public const string NewClaim = "newclaim";
        public const string ClaimDetail = "claimdetail";
        public const string Notifications = "//inbox";
        public const string Overtime = "overtime";
        public const string NewOvertime = "newovertime";
        public const string Corrections = "corrections";
        public const string NewCorrection = "newcorrection";
        public const string Goals = "goals";
        public const string GoalDetail = "goaldetail";
        public const string GoalCheckIn = "goalcheckin";
        public const string Biodata = "biodata";
        public const string NewBiodata = "newbiodata";
        public const string Feedback = "feedback";
        public const string FeedbackForm = "feedbackform";
        public const string FeedbackResult = "feedbackresult";
        public const string Schedule = "schedule";
        public const string ShiftPreferences = "shiftpreferences";
        public const string NewShiftPreference = "newshiftpreference";
        public const string ShiftSwaps = "shiftswaps";
        public const string NewShiftSwap = "newshiftswap";
        public const string OtherApprovalDetail = "otherapprovaldetail";
        public const string Subordinates = "subordinates";
        public const string WhoIsAway = "whoisaway";
        public const string FaceRegistration = "faceregistration";
        public const string AttendanceDetail = "attendancedetail";
        public const string DocumentSheet = "documentsheet";
        public const string AnnouncementDetail = "announcementdetail";
    }

    private bool _isExitPromptOpen;

    public AppShell()
    {
        InitializeComponent();

        // Halaman detail (push di atas tab)
        Routing.RegisterRoute(Routes.Attendance, typeof(AttendancePage));
        Routing.RegisterRoute(Routes.Leave, typeof(LeaveListPage));
        Routing.RegisterRoute(Routes.Payslip, typeof(PayslipPage));
        Routing.RegisterRoute(Routes.NewLeave, typeof(LeaveRequestPage));
        Routing.RegisterRoute(Routes.PayslipDetail, typeof(PayslipDetailPage));
        Routing.RegisterRoute(Routes.Approvals, typeof(ApprovalListPage));
        Routing.RegisterRoute(Routes.ApprovalDetail, typeof(ApprovalDetailPage));
        Routing.RegisterRoute(Routes.Claims, typeof(ClaimListPage));
        Routing.RegisterRoute(Routes.NewClaim, typeof(NewClaimPage));
        Routing.RegisterRoute(Routes.ClaimDetail, typeof(ClaimDetailPage));
        Routing.RegisterRoute(Routes.Overtime, typeof(OvertimeListPage));
        Routing.RegisterRoute(Routes.NewOvertime, typeof(NewOvertimePage));
        Routing.RegisterRoute(Routes.Corrections, typeof(CorrectionListPage));
        Routing.RegisterRoute(Routes.NewCorrection, typeof(NewCorrectionPage));
        Routing.RegisterRoute(Routes.Goals, typeof(GoalListPage));
        Routing.RegisterRoute(Routes.GoalDetail, typeof(GoalDetailPage));
        Routing.RegisterRoute(Routes.GoalCheckIn, typeof(GoalCheckInPage));
        Routing.RegisterRoute(Routes.Biodata, typeof(BiodataListPage));
        Routing.RegisterRoute(Routes.NewBiodata, typeof(NewBiodataPage));
        Routing.RegisterRoute(Routes.Feedback, typeof(FeedbackListPage));
        Routing.RegisterRoute(Routes.FeedbackForm, typeof(FeedbackFormPage));
        Routing.RegisterRoute(Routes.FeedbackResult, typeof(FeedbackResultPage));
        Routing.RegisterRoute(Routes.Schedule, typeof(SchedulePage));
        Routing.RegisterRoute(Routes.ShiftPreferences, typeof(ShiftPreferenceListPage));
        Routing.RegisterRoute(Routes.NewShiftPreference, typeof(NewShiftPreferencePage));
        Routing.RegisterRoute(Routes.ShiftSwaps, typeof(ShiftSwapListPage));
        Routing.RegisterRoute(Routes.NewShiftSwap, typeof(NewShiftSwapPage));
        Routing.RegisterRoute(Routes.OtherApprovalDetail, typeof(OtherApprovalDetailPage));
        Routing.RegisterRoute(Routes.Subordinates, typeof(SubordinatesPage));
        Routing.RegisterRoute(Routes.WhoIsAway, typeof(WhoIsAwayPage));
        Routing.RegisterRoute(Routes.FaceRegistration, typeof(FaceRegistrationPage));
        Routing.RegisterRoute(Routes.AttendanceDetail, typeof(AttendanceDetailPage));
        Routing.RegisterRoute(Routes.DocumentSheet, typeof(DocumentSheetPage));
        Routing.RegisterRoute(Routes.AnnouncementDetail, typeof(AnnouncementDetailPage));
    }

    protected override bool OnBackButtonPressed()
    {
        if (base.OnBackButtonPressed())
            return true;

        if (!_isExitPromptOpen)
        {
            _isExitPromptOpen = true;
            MainThread.BeginInvokeOnMainThread(async () =>
            {
                try
                {
                    var exit = await DisplayAlertAsync(
                        "Exit App",
                        "Are you sure you want to exit this application?",
                        "Exit",
                        "Cancel");
                    if (exit)
                        Application.Current?.Quit();
                }
                finally
                {
                    _isExitPromptOpen = false;
                }
            });
        }

        return true;
    }
}
