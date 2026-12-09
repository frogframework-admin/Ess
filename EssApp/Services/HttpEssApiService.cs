using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using EssApp.Models;

namespace EssApp.Services;

/// <summary>
/// Implementasi REST untuk FrogFrame ESS API v1 (/api/auth/login & /api/ess/v1/*).
/// </summary>
public class HttpEssApiService : IEssApiService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly HttpClient _http;
    private readonly SessionStore _session;
    private readonly ConcurrentDictionary<int, string> _leaveNameById = new();

    public HttpEssApiService(SessionStore session)
    {
        _session = session;
        _http = new HttpClient
        {
            BaseAddress = new Uri(AppSettings.ApiBaseUrl),
            Timeout = TimeSpan.FromSeconds(30)
        };
        _http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        if (_http.BaseAddress.Host != "localhost" && _http.BaseAddress.Port == 5080)
            _http.DefaultRequestHeaders.Host = $"localhost:{_http.BaseAddress.Port}";
    }

    // ---------- Auth & profil ----------
    public async Task<AuthResult> LoginAsync(string username, string password)
    {
        var login = await SendAsync<FrogLoginResponse>(
            HttpMethod.Post,
            "api/auth/login",
            new { userName = username, password });

        var employee = await FetchProfileWithTokenAsync(login.AccessToken, username);

        return new AuthResult
        {
            Token = login.AccessToken,
            ExpiresAt = DateTime.UtcNow.AddSeconds(login.ExpiresIn > 0 ? login.ExpiresIn : 3600),
            Employee = employee
        };
    }

    public async Task<Employee> GetProfileAsync()
    {
        var me = await SendAsync<FrogMeResponse>(HttpMethod.Get, "api/ess/v1/me");
        var home = await TryGetHomeAsync();
        return MapEmployee(me, home, null);
    }

    public async Task<Employee> UpdateProfileAsync(UpdateProfileRequest request)
    {
        await SendAsync<JsonElement>(
            HttpMethod.Post,
            "api/ess/v1/profile/change-requests",
            new
            {
                category = "Contact & address",
                changes = new
                {
                    mobile = request.Phone,
                    current_address = request.Address
                },
                reason = "Updated from ESS Mobile",
                submit = true
            });

        return await GetProfileAsync();
    }

    // ---------- Cuti ----------
    public async Task<IReadOnlyList<LeaveBalance>> GetLeaveBalancesAsync()
    {
        var res = await SendAsync<FrogLeaveTypesResponse>(HttpMethod.Get, "api/ess/v1/leave/types");
        return res.Items.Select(x => new LeaveBalance
        {
            Type = ParseLeaveType(x.LeaveType),
            Entitlement = (int)Math.Round(x.Allocated ?? 0),
            Used = (int)Math.Round(x.Used ?? 0)
        }).ToList();
    }

    public async Task<IReadOnlyList<LeaveRequest>> GetLeaveRequestsAsync()
    {
        var res = await SendAsync<FrogLeaveApplicationsResponse>(
            HttpMethod.Get,
            $"api/ess/v1/leave/applications?year={DateTime.Today.Year}");

        return res.Items.Select(x => MapLeaveRequest(x)).ToList();
    }

    public async Task<LeaveRequest> SubmitLeaveRequestAsync(NewLeaveRequest request)
    {
        var created = await SendAsync<FrogLeaveApplicationItem>(
            HttpMethod.Post,
            "api/ess/v1/leave/applications",
            new
            {
                leaveType = ToFrogLeaveType(request.Type),
                fromDate = request.StartDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                toDate = request.EndDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                halfDay = false,
                reason = request.Reason,
                submit = true
            });

        return MapLeaveRequest(created);
    }

    public async Task CancelLeaveRequestAsync(int id)
    {
        if (!_leaveNameById.TryGetValue(id, out var name))
            throw new InvalidOperationException("Leave request not found.");

        await SendAsync(HttpMethod.Post, $"api/ess/v1/leave/applications/{Uri.EscapeDataString(name)}/withdraw");
    }

    // ---------- Persetujuan (atasan) ----------
    public async Task<IReadOnlyList<LeaveRequest>> GetApprovalsAsync(bool pendingOnly)
    {
        if (!pendingOnly)
            return [];

        var res = await SendAsync<FrogApprovalsResponse>(HttpMethod.Get, "api/ess/v1/approvals");
        return res.Items
            .Where(x => string.Equals(x.Doctype, "LeaveApplication", StringComparison.OrdinalIgnoreCase))
            .Select(MapApprovalItemToLeaveRequest)
            .ToList();
    }

    public async Task<ApprovalDetail> GetApprovalDetailAsync(int leaveId)
    {
        if (!_leaveNameById.TryGetValue(leaveId, out var name))
            throw new InvalidOperationException("Approval item not found.");

        var res = await SendAsync<FrogApprovalDetailResponse>(
            HttpMethod.Get,
            $"api/ess/v1/approvals/LeaveApplication/{Uri.EscapeDataString(name)}");

        var req = MapApprovalItemToLeaveRequest(res.Summary);
        if (res.Details.ValueKind == JsonValueKind.Object)
        {
            if (res.Details.TryGetProperty("leaveType", out var lt))
                req.Type = ParseLeaveType(lt.GetString());
            if (res.Details.TryGetProperty("fromDate", out var fd) && DateTime.TryParse(fd.GetString(), out var fromDate))
                req.StartDate = fromDate;
            if (res.Details.TryGetProperty("toDate", out var td) && DateTime.TryParse(td.GetString(), out var toDate))
                req.EndDate = toDate;
            if (res.Details.TryGetProperty("totalDays", out var days) && days.TryGetDecimal(out var totalDays))
                req.TotalDays = (int)Math.Ceiling(totalDays);
        }

        return new ApprovalDetail { Request = req };
    }

    public async Task<LeaveRequest> ApproveLeaveAsync(int leaveId, string? note)
    {
        if (!_leaveNameById.TryGetValue(leaveId, out var name))
            throw new InvalidOperationException("Approval item not found.");

        await SendAsync(
            HttpMethod.Post,
            $"api/ess/v1/approvals/LeaveApplication/{Uri.EscapeDataString(name)}/approve",
            new { comment = note, action = (string?)null });

        return new LeaveRequest { Id = leaveId, Status = LeaveStatus.Approved, ApproverNote = note, DecidedAt = DateTime.Now };
    }

    public async Task<LeaveRequest> RejectLeaveAsync(int leaveId, string note)
    {
        if (!_leaveNameById.TryGetValue(leaveId, out var name))
            throw new InvalidOperationException("Approval item not found.");

        await SendAsync(
            HttpMethod.Post,
            $"api/ess/v1/approvals/LeaveApplication/{Uri.EscapeDataString(name)}/reject",
            new { comment = note, action = (string?)null });

        return new LeaveRequest { Id = leaveId, Status = LeaveStatus.Rejected, ApproverNote = note, DecidedAt = DateTime.Now };
    }

    // ---------- Klaim reimbursement (belum tersedia di FrogFrame ESS v1) ----------
    public Task<IReadOnlyList<ClaimLimit>> GetClaimLimitsAsync() =>
        Task.FromResult<IReadOnlyList<ClaimLimit>>([]);

    public Task<IReadOnlyList<Claim>> GetClaimsAsync() =>
        Task.FromResult<IReadOnlyList<Claim>>([]);

    public Task<Claim> GetClaimAsync(int claimId) =>
        throw new InvalidOperationException("Claim details are not available in ESS v1 backend.");

    public Task<byte[]> GetClaimReceiptAsync(int claimId) =>
        throw new InvalidOperationException("Claim receipts are not available in ESS v1 backend.");

    public Task<Claim> SubmitClaimAsync(NewClaimRequest request, ReceiptFile receipt) =>
        throw new InvalidOperationException("Claim submission is not available in ESS v1 backend.");

    public Task CancelClaimAsync(int claimId) =>
        throw new InvalidOperationException("Claim cancellation is not available in ESS v1 backend.");

    public Task<IReadOnlyList<Claim>> GetClaimApprovalsAsync(bool pendingOnly) =>
        Task.FromResult<IReadOnlyList<Claim>>([]);

    public Task<Claim> ApproveClaimAsync(int claimId, string? note) =>
        throw new InvalidOperationException("Claim approval is not available in ESS v1 backend.");

    public Task<Claim> RejectClaimAsync(int claimId, string note) =>
        throw new InvalidOperationException("Claim rejection is not available in ESS v1 backend.");

    // ---------- Absensi ----------
    public async Task<AttendanceRecord?> GetTodayAttendanceAsync()
    {
        var home = await SendAsync<FrogHomeResponse>(HttpMethod.Get, "api/ess/v1/home");
        if (home.Today is null)
            return null;

        return MapDayAttendance(home.Today.WorkDate, home.Today.Attendance, home.Today.Punches);
    }

    public async Task<IReadOnlyList<AttendanceRecord>> GetAttendanceHistoryAsync(int year, int month)
    {
        var start = new DateTime(year, month, 1);
        var end = new DateTime(year, month, DateTime.DaysInMonth(year, month));
        if (end > DateTime.Today)
            end = DateTime.Today;
        if (start > end)
            return [];

        var url = $"api/ess/v1/attendance?from={start:yyyy-MM-dd}&to={end:yyyy-MM-dd}";
        var res = await SendAsync<FrogAttendanceHistoryResponse>(HttpMethod.Get, url);

        var list = new List<AttendanceRecord>();
        foreach (var day in res.Days)
        {
            var rec = MapDayAttendance(day.Date, day.Attendance, day.Punches);
            if (rec is not null)
                list.Add(rec);
        }
        return list;
    }

    public Task<AttendanceRecord> ClockInAsync(ClockRequest request) =>
        SubmitPunchAsync("in", request);

    public Task<AttendanceRecord> ClockOutAsync(ClockRequest request) =>
        SubmitPunchAsync("out", request);

    private async Task<AttendanceRecord> SubmitPunchAsync(string type, ClockRequest request)
    {
        var payload = new
        {
            id = Guid.NewGuid().ToString(),
            type,
            latitude = request.Latitude,
            longitude = request.Longitude,
            accuracy = 15.0,
            isMockLocation = false,
            isOffline = false,
            deviceTime = request.Timestamp.ToString("yyyy-MM-ddTHH:mm:sszzz", CultureInfo.InvariantCulture),
            deviceId = GetOrCreateDeviceId(),
            deviceInfo = $"{DeviceInfo.Manufacturer} {DeviceInfo.Model} / {DeviceInfo.Platform} {DeviceInfo.VersionString}",
            appVersion = AppInfo.VersionString
        };

        using var response = await SendRawAsync(HttpMethod.Post, "api/ess/v1/attendance/punches", payload, allow422Punch: true);
        var punch = await response.Content.ReadFromJsonAsync<FrogPunchResponse>(JsonOptions)
                    ?? throw new InvalidOperationException("Empty punch response.");

        if (string.Equals(punch.Status, "rejected", StringComparison.OrdinalIgnoreCase))
        {
            var reason = punch.Reasons.FirstOrDefault()?.Message ?? "Attendance punch was rejected by the server.";
            throw new InvalidOperationException(reason);
        }

        return await GetTodayAttendanceAsync() ?? new AttendanceRecord
        {
            Date = DateTime.Today,
            ClockIn = type == "in" ? DateTime.Now : null,
            ClockOut = type == "out" ? DateTime.Now : null,
            Location = punch.Location?.Name ?? punch.Location?.Code
        };
    }

    // ---------- Payroll & info ----------
    public async Task<IReadOnlyList<Payslip>> GetPayslipsAsync(int year)
    {
        var res = await SendAsync<FrogPayslipsResponse>(HttpMethod.Get, $"api/ess/v1/payslips?year={year}");
        var list = new List<Payslip>();

        foreach (var item in res.Items)
        {
            var period = DateTime.TryParseExact(item.Period, "yyyy-MM", CultureInfo.InvariantCulture, DateTimeStyles.None, out var p)
                ? p
                : DateTime.Today;

            var payslip = new Payslip
            {
                Id = StableId(item.Name),
                Period = period,
                PayDate = period.AddMonths(1).AddDays(-1),
                Items =
                [
                    new PayslipItem("Gross Earnings", item.GrossEarnings),
                    new PayslipItem("Income Tax (PPh 21)", item.Pph21, isDeduction: true)
                ]
            };

            list.Add(payslip);
        }

        return list;
    }

    public Task<IReadOnlyList<Announcement>> GetAnnouncementsAsync() =>
        Task.FromResult<IReadOnlyList<Announcement>>([]);

    // ---------- Notifikasi & perangkat ----------
    public Task<IReadOnlyList<AppNotification>> GetNotificationsAsync() =>
        Task.FromResult<IReadOnlyList<AppNotification>>([]);

    public Task<int> GetUnreadNotificationCountAsync() =>
        Task.FromResult(0);

    public Task MarkNotificationReadAsync(int notificationId) => Task.CompletedTask;
    public Task MarkAllNotificationsReadAsync() => Task.CompletedTask;
    public Task RegisterDeviceAsync(DeviceRegistration registration) => Task.CompletedTask;
    public Task UnregisterDeviceAsync(string token) => Task.CompletedTask;

    // ---------- Helper ----------
    private async Task<Employee> FetchProfileWithTokenAsync(string token, string username)
    {
        using var meReq = new HttpRequestMessage(HttpMethod.Get, "api/ess/v1/me");
        meReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var meRes = await _http.SendAsync(meReq);

        if (!meRes.IsSuccessStatusCode)
        {
            var msg = await TryReadErrorAsync(meRes);
            throw new InvalidOperationException(msg ?? $"Failed to load profile ({(int)meRes.StatusCode}).");
        }

        var me = await meRes.Content.ReadFromJsonAsync<FrogMeResponse>(JsonOptions)
                 ?? throw new InvalidOperationException("Empty profile response.");

        FrogHomeResponse? home = null;
        try
        {
            using var homeReq = new HttpRequestMessage(HttpMethod.Get, "api/ess/v1/home");
            homeReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            using var homeRes = await _http.SendAsync(homeReq);
            if (homeRes.IsSuccessStatusCode)
                home = await homeRes.Content.ReadFromJsonAsync<FrogHomeResponse>(JsonOptions);
        }
        catch
        {
            // Abaikan bila gagal memuat summary home saat login
        }

        return MapEmployee(me, home, username);
    }

    private async Task<FrogHomeResponse?> TryGetHomeAsync()
    {
        try
        {
            return await SendAsync<FrogHomeResponse>(HttpMethod.Get, "api/ess/v1/home");
        }
        catch
        {
            return null;
        }
    }

    private async Task<T> SendAsync<T>(HttpMethod method, string url, object? body = null)
    {
        using var response = await SendRawAsync(method, url, body);
        return await response.Content.ReadFromJsonAsync<T>(JsonOptions)
               ?? throw new InvalidOperationException("Empty server response.");
    }

    private async Task SendAsync(HttpMethod method, string url, object? body = null)
    {
        using var response = await SendRawAsync(method, url, body);
    }

    private async Task<HttpResponseMessage> SendRawAsync(
        HttpMethod method,
        string url,
        object? body = null,
        HttpContent? content = null,
        bool allow422Punch = false)
    {
        using var request = new HttpRequestMessage(method, url);

        if (!string.IsNullOrEmpty(_session.Token))
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _session.Token);

        if (content is not null)
            request.Content = content;
        else if (body is not null)
            request.Content = JsonContent.Create(body, options: JsonOptions);

        var response = await _http.SendAsync(request);

        if (response.StatusCode == HttpStatusCode.Unauthorized)
        {
            response.Dispose();
            throw new UnauthorizedAccessException("Session expired.");
        }

        if (allow422Punch && (int)response.StatusCode == 422)
            return response;

        if (!response.IsSuccessStatusCode)
        {
            var message = await TryReadErrorAsync(response);
            var code = (int)response.StatusCode;
            response.Dispose();
            throw new InvalidOperationException(message ?? $"Server returned status {code}.");
        }

        return response;
    }

    private static async Task<string?> TryReadErrorAsync(HttpResponseMessage response)
    {
        try
        {
            var raw = await response.Content.ReadAsStringAsync();
            if (string.IsNullOrWhiteSpace(raw))
                return null;

            var problem = JsonSerializer.Deserialize<FrogProblemDetails>(raw, JsonOptions);
            if (problem is not null)
            {
                var firstError = problem.Errors?.FirstOrDefault()?.Message;
                if (!string.IsNullOrWhiteSpace(firstError)) return firstError;
                if (!string.IsNullOrWhiteSpace(problem.Detail)) return problem.Detail;
                if (!string.IsNullOrWhiteSpace(problem.Message)) return problem.Message;
                if (!string.IsNullOrWhiteSpace(problem.Title)) return problem.Title;
            }
        }
        catch
        {
            // Fallback ke pesan status default
        }

        return null;
    }

    private static Employee MapEmployee(FrogMeResponse me, FrogHomeResponse? home, string? email) => new()
    {
        Id = StableId(me.Employee),
        EmployeeNo = me.Employee,
        FullName = me.FullName,
        Email = email ?? string.Empty,
        Position = string.IsNullOrWhiteSpace(me.JobTitle) ? (me.Position ?? string.Empty) : me.JobTitle,
        Department = me.OrganizationUnit ?? string.Empty,
        ManagerName = me.ReportsTo ?? string.Empty,
        IsManager = (home?.PendingApprovals ?? 0) > 0,
        JoinDate = DateTime.Today
    };

    private LeaveRequest MapLeaveRequest(FrogLeaveApplicationItem item)
    {
        var id = StableId(item.Name);
        _leaveNameById[id] = item.Name;

        _ = DateTime.TryParse(item.FromDate, out var start);
        _ = DateTime.TryParse(item.ToDate, out var end);

        return new LeaveRequest
        {
            Id = id,
            Type = ParseLeaveType(item.LeaveType),
            StartDate = start,
            EndDate = end,
            TotalDays = Math.Max(1, (int)Math.Ceiling(item.TotalDays)),
            Reason = item.Reason ?? string.Empty,
            Status = ParseLeaveStatus(item.State),
            CreatedAt = start,
            ApproverName = item.Approver
        };
    }

    private LeaveRequest MapApprovalItemToLeaveRequest(FrogApprovalItem item)
    {
        var id = StableId(item.Name);
        _leaveNameById[id] = item.Name;

        return new LeaveRequest
        {
            Id = id,
            EmployeeNo = item.Employee ?? string.Empty,
            EmployeeName = item.EmployeeName ?? item.Employee ?? string.Empty,
            Reason = item.Reason ?? item.Title ?? string.Empty,
            Status = ParseLeaveStatus(item.State),
            CreatedAt = item.SubmittedAt?.LocalDateTime ?? DateTime.Now
        };
    }

    private static AttendanceRecord? MapDayAttendance(
        string? dateStr,
        FrogAttendanceDto? attendance,
        List<FrogPunchDto>? punches)
    {
        var hasPunches = punches is { Count: > 0 };
        if (attendance is null && !hasPunches)
            return null;

        var date = DateTime.TryParse(attendance?.Date ?? dateStr, out var d) ? d : DateTime.Today;
        DateTime? checkIn = DateTimeOffset.TryParse(attendance?.CheckIn, out var ci) ? ci.LocalDateTime : null;
        DateTime? checkOut = DateTimeOffset.TryParse(attendance?.CheckOut, out var co) ? co.LocalDateTime : null;

        if (checkIn is null && hasPunches)
        {
            var firstIn = punches!.FirstOrDefault(p => string.Equals(p.Type, "in", StringComparison.OrdinalIgnoreCase));
            if (firstIn is not null && DateTimeOffset.TryParse(firstIn.LocalTime ?? firstIn.PunchTime, out var pi))
                checkIn = pi.LocalDateTime;
        }

        if (checkOut is null && hasPunches)
        {
            var lastOut = punches!.LastOrDefault(p => string.Equals(p.Type, "out", StringComparison.OrdinalIgnoreCase));
            if (lastOut is not null && DateTimeOffset.TryParse(lastOut.LocalTime ?? lastOut.PunchTime, out var po))
                checkOut = po.LocalDateTime;
        }

        return new AttendanceRecord
        {
            Date = date,
            ClockIn = checkIn,
            ClockOut = checkOut,
            IsLate = (attendance?.LateMinutes ?? 0) > 0,
            Location = punches?.FirstOrDefault()?.Location
        };
    }

    private static int StableId(string key)
    {
        unchecked
        {
            var hash = 23;
            foreach (var c in key)
                hash = hash * 31 + c;
            return Math.Abs(hash == int.MinValue ? 1 : hash);
        }
    }

    private static string GetOrCreateDeviceId()
    {
        const string key = "ess_device_id";
        var existing = Preferences.Default.Get(key, string.Empty);
        if (!string.IsNullOrEmpty(existing))
            return existing;

        var created = Guid.NewGuid().ToString("N");
        Preferences.Default.Set(key, created);
        return created;
    }

    private static LeaveType ParseLeaveType(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return LeaveType.Annual;
        if (value.Contains("Sick", StringComparison.OrdinalIgnoreCase) || value.Contains("Sakit", StringComparison.OrdinalIgnoreCase))
            return LeaveType.Sick;
        if (value.Contains("Unpaid", StringComparison.OrdinalIgnoreCase) || value.Contains("Tanpa", StringComparison.OrdinalIgnoreCase))
            return LeaveType.Unpaid;
        if (value.Contains("Special", StringComparison.OrdinalIgnoreCase) || value.Contains("Khusus", StringComparison.OrdinalIgnoreCase))
            return LeaveType.Special;
        return LeaveType.Annual;
    }

    private static string ToFrogLeaveType(LeaveType type) => type switch
    {
        LeaveType.Annual => "Annual Leave",
        LeaveType.Sick => "Sick Leave",
        LeaveType.Special => "Special Leave",
        LeaveType.Unpaid => "Unpaid Leave",
        _ => "Annual Leave"
    };

    private static LeaveStatus ParseLeaveStatus(string? state) => state?.ToLowerInvariant() switch
    {
        "approved" => LeaveStatus.Approved,
        "rejected" => LeaveStatus.Rejected,
        "cancelled" or "withdrawn" => LeaveStatus.Cancelled,
        _ => LeaveStatus.Pending
    };

    // ---------- DTOs ----------
    private sealed record FrogLoginResponse(string TokenType, string AccessToken, int ExpiresIn, string RefreshToken);

    private sealed class FrogProblemDetails
    {
        public string? Title { get; set; }
        public string? Detail { get; set; }
        public string? Message { get; set; }
        public List<FrogFieldError>? Errors { get; set; }
    }

    private sealed class FrogFieldError
    {
        public string? Path { get; set; }
        public string? Message { get; set; }
    }

    private sealed class FrogMeResponse
    {
        public string Employee { get; set; } = string.Empty;
        public string FullName { get; set; } = string.Empty;
        public string? JobTitle { get; set; }
        public string? Position { get; set; }
        public string? OrganizationUnit { get; set; }
        public string? ReportsTo { get; set; }
    }

    private sealed class FrogHomeResponse
    {
        public FrogHomeToday? Today { get; set; }
        public int PendingApprovals { get; set; }
    }

    private sealed class FrogHomeToday
    {
        public string? WorkDate { get; set; }
        public List<FrogPunchDto>? Punches { get; set; }
        public FrogAttendanceDto? Attendance { get; set; }
    }

    private sealed class FrogAttendanceHistoryResponse
    {
        public List<FrogAttendanceDay> Days { get; set; } = [];
    }

    private sealed class FrogAttendanceDay
    {
        public string? Date { get; set; }
        public FrogAttendanceDto? Attendance { get; set; }
        public List<FrogPunchDto>? Punches { get; set; }
    }

    private sealed class FrogAttendanceDto
    {
        public string? Date { get; set; }
        public string? CheckIn { get; set; }
        public string? CheckOut { get; set; }
        public int? LateMinutes { get; set; }
    }

    private sealed class FrogPunchDto
    {
        public string? Type { get; set; }
        public string? PunchTime { get; set; }
        public string? LocalTime { get; set; }
        public string? Location { get; set; }
    }

    private sealed class FrogPunchResponse
    {
        public string? Status { get; set; }
        public List<FrogFieldError> Reasons { get; set; } = [];
        public FrogPunchLocation? Location { get; set; }
    }

    private sealed class FrogPunchLocation
    {
        public string? Code { get; set; }
        public string? Name { get; set; }
    }

    private sealed class FrogLeaveTypesResponse
    {
        public List<FrogLeaveTypeItem> Items { get; set; } = [];
    }

    private sealed class FrogLeaveTypeItem
    {
        public string LeaveType { get; set; } = string.Empty;
        public decimal? Allocated { get; set; }
        public decimal? Used { get; set; }
    }

    private sealed class FrogLeaveApplicationsResponse
    {
        public List<FrogLeaveApplicationItem> Items { get; set; } = [];
    }

    private sealed class FrogLeaveApplicationItem
    {
        public string Name { get; set; } = string.Empty;
        public string? LeaveType { get; set; }
        public string? FromDate { get; set; }
        public string? ToDate { get; set; }
        public decimal TotalDays { get; set; }
        public string? Reason { get; set; }
        public string? Approver { get; set; }
        public string? State { get; set; }
    }

    private sealed class FrogPayslipsResponse
    {
        public List<FrogPayslipItem> Items { get; set; } = [];
    }

    private sealed class FrogPayslipItem
    {
        public string Name { get; set; } = string.Empty;
        public string Period { get; set; } = string.Empty;
        public decimal GrossEarnings { get; set; }
        public decimal Pph21 { get; set; }
    }

    private sealed class FrogApprovalsResponse
    {
        public List<FrogApprovalItem> Items { get; set; } = [];
    }

    private sealed class FrogApprovalItem
    {
        public string Doctype { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string? Employee { get; set; }
        public string? EmployeeName { get; set; }
        public string? Title { get; set; }
        public string? Reason { get; set; }
        public string? State { get; set; }
        public DateTimeOffset? SubmittedAt { get; set; }
    }

    private sealed class FrogApprovalDetailResponse
    {
        public FrogApprovalItem Summary { get; set; } = new();
        public JsonElement Details { get; set; }
    }
}
