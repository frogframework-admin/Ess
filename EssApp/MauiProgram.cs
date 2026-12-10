using System.Globalization;
using EssApp.Services;
using EssApp.Services.Push;
using EssApp.ViewModels;
using EssApp.Views;
using Microsoft.Extensions.Logging;

namespace EssApp;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        // English date & currency formatting
        var culture = new CultureInfo("en-US");
        CultureInfo.DefaultThreadCurrentCulture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;
        CultureInfo.CurrentCulture = culture;
        CultureInfo.CurrentUICulture = culture;

        var builder = MauiApp.CreateBuilder();
        builder.UseMauiApp<App>();

#if DEBUG
        builder.Logging.AddDebug();
#endif

        // ---------- Services ----------
        builder.Services.AddSingleton<SessionStore>();
        builder.Services.AddSingleton<IDialogService, DialogService>();
        builder.Services.AddSingleton<IAuthService, AuthService>();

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

        return builder.Build();
    }
}
