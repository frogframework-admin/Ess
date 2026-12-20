using System.Globalization;
using EssApp.Services;
using EssApp.Services.Push;
using EssApp.ViewModels;
using EssApp.Views;
using Camera.MAUI;
using Microsoft.Extensions.Logging;

namespace EssApp;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var culture = new CultureInfo("en-US");
        culture.NumberFormat = (NumberFormatInfo)CultureInfo.GetCultureInfo("id-ID").NumberFormat.Clone();
        CultureInfo.DefaultThreadCurrentCulture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;
        CultureInfo.CurrentCulture = culture;
        CultureInfo.CurrentUICulture = culture;

        var builder = MauiApp.CreateBuilder();
        builder.UseMauiApp<App>()
            .UseMauiCameraView()
            .ConfigureFonts(fonts =>
            {
                fonts.AddFont("Roboto-Regular.ttf", "RobotoRegular");
                fonts.AddFont("Roboto-Medium.ttf", "RobotoMedium");
                fonts.AddFont("MaterialSymbolsRounded.ttf", EssApp.Controls.Icons.FontFamily);
            });

#if ANDROID
        // Ripple Material pada Border yang bisa diketuk (lihat Platforms/Android/BorderRipple.cs)
        BorderRipple.Register();
        // Hilangkan garis bawah bawaan Android pada Entry, Editor, Picker, DatePicker, TimePicker, SearchBar
        BorderlessInputs.Register();
#endif

#if DEBUG
        builder.Logging.AddDebug();
#endif

        // ---------- Services ----------
        builder.Services.AddSingleton<SessionStore>();
        builder.Services.AddSingleton<IDialogService, DialogService>();
        builder.Services.AddSingleton<IAuthService, AuthService>();
        // Pengenalan wajah di perangkat (YuNet + SFace via ONNX Runtime)
        builder.Services.AddSingleton<EssApp.Services.Face.FaceService>();

        // Push notification
        builder.Services.AddSingleton<IPushNotificationService, PushNotificationService>();
        builder.Services.AddSingleton<PushRegistrationService>();
        builder.Services.AddSingleton<NotificationRouter>();

        if (AppSettings.UseMockApi)
            builder.Services.AddSingleton<IEssApiService, MockEssApiService>();
        else
            builder.Services.AddSingleton<IEssApiService, HttpEssApiService>();

        // ---------- Shell ----------
        builder.Services.AddSingleton<AppShell>();

        // ---------- ViewModels ----------
        builder.Services.AddTransient<LoginViewModel>();
        builder.Services.AddTransient<DashboardViewModel>();
        builder.Services.AddTransient<AttendanceViewModel>();
        builder.Services.AddTransient<LeaveViewModel>();
        builder.Services.AddTransient<LeaveRequestViewModel>();
        builder.Services.AddTransient<PayslipViewModel>();
        builder.Services.AddTransient<PayslipDetailViewModel>();
        builder.Services.AddTransient<ProfileViewModel>();
        builder.Services.AddTransient<ApprovalListViewModel>();
        builder.Services.AddTransient<ApprovalDetailViewModel>();
        builder.Services.AddTransient<ClaimListViewModel>();
        builder.Services.AddTransient<NewClaimViewModel>();
        builder.Services.AddTransient<ClaimDetailViewModel>();
        builder.Services.AddTransient<NotificationsViewModel>();
        builder.Services.AddTransient<OvertimeListViewModel>();
        builder.Services.AddTransient<NewOvertimeViewModel>();
        builder.Services.AddTransient<CorrectionListViewModel>();
        builder.Services.AddTransient<NewCorrectionViewModel>();
        builder.Services.AddTransient<GoalListViewModel>();
        builder.Services.AddTransient<GoalDetailViewModel>();
        builder.Services.AddTransient<GoalCheckInViewModel>();
        builder.Services.AddTransient<BiodataListViewModel>();
        builder.Services.AddTransient<NewBiodataViewModel>();
        builder.Services.AddTransient<FeedbackListViewModel>();
        builder.Services.AddTransient<FeedbackFormViewModel>();
        builder.Services.AddTransient<FeedbackResultViewModel>();
        builder.Services.AddTransient<ScheduleViewModel>();
        builder.Services.AddTransient<ShiftPreferenceListViewModel>();
        builder.Services.AddTransient<NewShiftPreferenceViewModel>();
        builder.Services.AddTransient<ShiftSwapListViewModel>();
        builder.Services.AddTransient<NewShiftSwapViewModel>();
        builder.Services.AddTransient<OtherApprovalDetailViewModel>();
        builder.Services.AddTransient<SubordinatesViewModel>();
        builder.Services.AddTransient<WhoIsAwayViewModel>();
        builder.Services.AddTransient<AttendanceDetailViewModel>();
        builder.Services.AddTransient<FaceRegistrationViewModel>();
        builder.Services.AddTransient<RequestViewModel>();
        builder.Services.AddTransient<DocumentSheetViewModel>();
        builder.Services.AddTransient<AnnouncementDetailViewModel>();

        // ---------- Pages ----------
        builder.Services.AddTransient<LoginPage>();
        builder.Services.AddTransient<DashboardPage>();
        builder.Services.AddTransient<AttendancePage>();
        builder.Services.AddTransient<LeaveListPage>();
        builder.Services.AddTransient<LeaveRequestPage>();
        builder.Services.AddTransient<PayslipPage>();
        builder.Services.AddTransient<PayslipDetailPage>();
        builder.Services.AddTransient<ProfilePage>();
        builder.Services.AddTransient<ApprovalListPage>();
        builder.Services.AddTransient<ApprovalDetailPage>();
        builder.Services.AddTransient<ClaimListPage>();
        builder.Services.AddTransient<NewClaimPage>();
        builder.Services.AddTransient<ClaimDetailPage>();
        builder.Services.AddTransient<NotificationsPage>();
        builder.Services.AddTransient<OvertimeListPage>();
        builder.Services.AddTransient<NewOvertimePage>();
        builder.Services.AddTransient<CorrectionListPage>();
        builder.Services.AddTransient<NewCorrectionPage>();
        builder.Services.AddTransient<FaceRegistrationPage>();
        builder.Services.AddTransient<GoalListPage>();
        builder.Services.AddTransient<GoalDetailPage>();
        builder.Services.AddTransient<GoalCheckInPage>();
        builder.Services.AddTransient<BiodataListPage>();
        builder.Services.AddTransient<NewBiodataPage>();
        builder.Services.AddTransient<FeedbackListPage>();
        builder.Services.AddTransient<FeedbackFormPage>();
        builder.Services.AddTransient<FeedbackResultPage>();
        builder.Services.AddTransient<SchedulePage>();
        builder.Services.AddTransient<ShiftPreferenceListPage>();
        builder.Services.AddTransient<NewShiftPreferencePage>();
        builder.Services.AddTransient<ShiftSwapListPage>();
        builder.Services.AddTransient<NewShiftSwapPage>();
        builder.Services.AddTransient<OtherApprovalDetailPage>();
        builder.Services.AddTransient<SubordinatesPage>();
        builder.Services.AddTransient<WhoIsAwayPage>();
        builder.Services.AddTransient<AttendanceDetailPage>();
        builder.Services.AddTransient<RequestPage>();
        builder.Services.AddTransient<DocumentSheetPage>();
        builder.Services.AddTransient<AnnouncementDetailPage>();

        return builder.Build();
    }
}
