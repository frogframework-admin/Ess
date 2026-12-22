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
    Task<byte[]?> GetEmployeePhotoAsync(string? photoUrl);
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
    Task<IReadOnlyList<ClaimTypeOption>> GetClaimTypesAsync();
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
    /// <summary>Kebijakan HR: absen wajib disertai foto (ess_require_photo).</summary>
    Task<bool> IsPunchPhotoRequiredAsync();
    Task<AttendanceRecord> ClockInAsync(ClockRequest request);
    Task<AttendanceRecord> ClockOutAsync(ClockRequest request);

    // Registrasi & pencocokan wajah (FaceRegistration; HR memverifikasi sebelum aktif)
    Task<FaceStatus> GetFaceStatusAsync();
    /// <summary>Template aktif untuk dicocokkan di perangkat; null bila belum ada registrasi yang aktif.</summary>
    Task<FaceTemplate?> GetFaceTemplateAsync();
    Task RegisterFaceAsync(FaceRegistrationRequest request);

    // Jadwal kerja & preferensi shift
    Task<IReadOnlyList<ScheduleDay>> GetScheduleAsync(DateTime month);
    Task<IReadOnlyList<ShiftPreference>> GetShiftPreferencesAsync();
    Task<ShiftPreference> SubmitShiftPreferenceAsync(NewShiftPreferenceRequest request);

    // Lembur & koreksi absensi (pribadi)
    Task<IReadOnlyList<OvertimeRequest>> GetOvertimeRequestsAsync();
    Task<OvertimeRequest> SubmitOvertimeRequestAsync(NewOvertimeRequest request);
    Task CancelOvertimeRequestAsync(int id);

    Task<IReadOnlyList<AttendanceCorrection>> GetCorrectionsAsync();
    Task<AttendanceCorrection> SubmitCorrectionAsync(NewCorrectionRequest request);
    Task CancelCorrectionAsync(int id);

    Task<IReadOnlyList<Payslip>> GetPayslipsAsync(int year);
    /// <summary>Rincian lengkap satu slip (komponen pendapatan dan potongan).</summary>
    Task<Payslip> GetPayslipDetailAsync(Payslip payslip);
    /// <summary>Mengunduh PDF slip ke penyimpanan sementara aplikasi dan mengembalikan path file.</summary>
    Task<string> DownloadPayslipPdfAsync(Payslip payslip);

    Task<IReadOnlyList<Announcement>> GetAnnouncementsAsync();
    Task<Announcement> GetAnnouncementDetailAsync(int id);
    Task AcknowledgeAnnouncementAsync(int id);

    // Persetujuan lain (lembur, koreksi absensi, tukar shift, dsb.) untuk atasan
    Task<IReadOnlyList<OtherApproval>> GetOtherApprovalsAsync(bool pendingOnly);
    Task<OtherApproval> GetOtherApprovalAsync(int id);
    Task DecideOtherApprovalAsync(int id, bool approve, string? note);

    // Tukar shift
    Task<IReadOnlyList<Goal>> GetGoalsAsync(GoalScope scope, string? period = null);
    Task<Goal> GetGoalAsync(string name);
    Task<Goal> CheckInGoalAsync(string name, int keyResultIndex, GoalCheckIn checkIn);

    Task<IReadOnlyList<BiodataCategory>> GetBiodataAsync();
    Task<IReadOnlyList<BiodataChangeRequest>> GetBiodataChangeRequestsAsync();
    Task<BiodataChangeRequest> SubmitBiodataChangeAsync(NewBiodataChangeRequest request);
    Task WithdrawBiodataChangeAsync(string name);

    Task<IReadOnlyList<FeedbackRequest>> GetFeedbackRequestsAsync();
    Task<FeedbackForm> GetFeedbackFormAsync(string name);
    Task<FeedbackForm> SaveFeedbackAsync(string name, IReadOnlyList<FeedbackAnswerInput> answers, string? overallComment, bool submit);
    Task<IReadOnlyList<FeedbackResult>> GetFeedbackResultsAsync();

    Task<ShiftSwapList> GetShiftSwapsAsync();
    Task<ShiftSwap> SubmitShiftSwapAsync(NewShiftSwapRequest request);
    /// <param name="answer">accept, decline atau withdraw</param>
    Task AnswerShiftSwapAsync(int id, string answer, string? comment);

    // Notifikasi in-app & registrasi perangkat push
    Task<IReadOnlyList<AppNotification>> GetNotificationsAsync(bool includeArchived = false);
    Task<int> GetUnreadNotificationCountAsync();
    Task MarkNotificationReadAsync(int notificationId);
    Task ArchiveNotificationAsync(int notificationId);
    Task UnarchiveNotificationAsync(int notificationId);
    Task MarkAllNotificationsReadAsync();
    Task RegisterDeviceAsync(DeviceRegistration registration);
    Task UnregisterDeviceAsync(string token);

    // Daftar bawahan langsung (paginated)
    Task<SubordinatesPage> GetSubordinatesAsync(string? search = null, int skip = 0, int take = 10, bool includeInactive = false);

    // Complete read-only document sheet (Inbox / Approvals) & file preview download
    Task<DocumentSheet> GetDocumentSheetAsync(string docType, string docName);
    Task<DocumentSheet> RunDocumentActionAsync(string docType, string docName, string action, string? comment);
    Task<string> DownloadFileToCacheAsync(string relativeUrl, string fileName);

    // Daftar karyawan cuti / libur (paginated, default take mengikuti server WhoIsAwayPageSize)
    Task<WhoIsAwayPage> GetWhoIsAwayAsync(string scope = "today", string? search = null, int skip = 0, int? take = null);
}
