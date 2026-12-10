using EssApp.Models;

namespace EssApp.Services;

/// <summary>
/// Kontrak ke backend ESS. Implementasi: MockEssApiService (demo) dan HttpEssApiService (REST).
/// Error bisnis dilempar sebagai InvalidOperationException (pesan siap tampil),
/// sesi tidak valid sebagai UnauthorizedAccessException.
/// </summary>
public interface IEssApiService
{
    Task<AuthResult> LoginAsync(string username, string password);

    Task<Employee> GetProfileAsync();
    Task<Employee> UpdateProfileAsync(UpdateProfileRequest request);

    Task<IReadOnlyList<LeaveBalance>> GetLeaveBalancesAsync();
    Task<IReadOnlyList<LeaveRequest>> GetLeaveRequestsAsync();
    Task<LeaveRequest> SubmitLeaveRequestAsync(NewLeaveRequest request);
    Task CancelLeaveRequestAsync(int id);

    // Persetujuan (khusus atasan)
    Task<IReadOnlyList<LeaveRequest>> GetApprovalsAsync(bool pendingOnly);
    Task<ApprovalDetail> GetApprovalDetailAsync(int leaveId);
    Task<LeaveRequest> ApproveLeaveAsync(int leaveId, string? note);
    Task<LeaveRequest> RejectLeaveAsync(int leaveId, string note);

    // Klaim reimbursement
    Task<IReadOnlyList<ClaimLimit>> GetClaimLimitsAsync();
    Task<IReadOnlyList<Claim>> GetClaimsAsync();
    Task<Claim> GetClaimAsync(int claimId);
    Task<byte[]> GetClaimReceiptAsync(int claimId);
    Task<Claim> SubmitClaimAsync(NewClaimRequest request, ReceiptFile receipt);
    Task CancelClaimAsync(int claimId);

    // Persetujuan klaim (khusus atasan)
    Task<IReadOnlyList<Claim>> GetClaimApprovalsAsync(bool pendingOnly);
    Task<Claim> ApproveClaimAsync(int claimId, string? note);
    Task<Claim> RejectClaimAsync(int claimId, string note);

    Task<AttendanceRecord?> GetTodayAttendanceAsync();
    Task<IReadOnlyList<AttendanceRecord>> GetAttendanceHistoryAsync(int year, int month);
    Task<AttendanceRecord> ClockInAsync(ClockRequest request);
    Task<AttendanceRecord> ClockOutAsync(ClockRequest request);

    // Lembur & koreksi absensi (pribadi)
    Task<IReadOnlyList<OvertimeRequest>> GetOvertimeRequestsAsync();
    Task<OvertimeRequest> SubmitOvertimeRequestAsync(NewOvertimeRequest request);
    Task CancelOvertimeRequestAsync(int id);

    Task<IReadOnlyList<AttendanceCorrection>> GetCorrectionsAsync();
    Task<AttendanceCorrection> SubmitCorrectionAsync(NewCorrectionRequest request);
    Task CancelCorrectionAsync(int id);

    Task<IReadOnlyList<Payslip>> GetPayslipsAsync(int year);

    Task<IReadOnlyList<Announcement>> GetAnnouncementsAsync();

    // Notifikasi in-app & registrasi perangkat push
    Task<IReadOnlyList<AppNotification>> GetNotificationsAsync();
    Task<int> GetUnreadNotificationCountAsync();
    Task MarkNotificationReadAsync(int notificationId);
    Task MarkAllNotificationsReadAsync();
    Task RegisterDeviceAsync(DeviceRegistration registration);
    Task UnregisterDeviceAsync(string token);
}
