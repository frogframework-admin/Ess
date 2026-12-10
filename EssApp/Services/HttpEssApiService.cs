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
    private readonly ConcurrentDictionary<int, string> _claimNameById = new();
    private readonly ConcurrentDictionary<int, string> _overtimeNameById = new();
    private readonly ConcurrentDictionary<int, string> _correctionNameById = new();
    private readonly ConcurrentDictionary<int, bool> _claimIsApproval = new();
    private readonly ConcurrentDictionary<int, Guid> _notificationGuidById = new();
    private readonly ConcurrentDictionary<int, (byte[] Data, string ContentType)> _receiptCache = new();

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
            RefreshToken = login.RefreshToken,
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
        var name = await ResolveLeaveNameAsync(id, "Pengajuan cuti tidak ditemukan.");

        await SendAsync(HttpMethod.Post, $"api/ess/v1/leave/applications/{Uri.EscapeDataString(name)}/withdraw");
    }

    // ---------- Lembur ----------
    public async Task<IReadOnlyList<OvertimeRequest>> GetOvertimeRequestsAsync()
    {
        var res = await SendAsync<FrogOvertimeResponse>(HttpMethod.Get, "api/ess/v1/overtime");
        return res.Items.Select(MapOvertime).OrderByDescending(o => o.Date).ToList();
    }

    public async Task<OvertimeRequest> SubmitOvertimeRequestAsync(NewOvertimeRequest request)
    {
        var created = await SendAsync<FrogOvertimeItem>(
            HttpMethod.Post,
            "api/ess/v1/overtime",
            new
            {
                date = request.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                hours = request.Hours,
                reason = request.Reason,
                submit = true
            });
        return MapOvertime(created);
    }

    public async Task CancelOvertimeRequestAsync(int id)
    {
        if (!_overtimeNameById.ContainsKey(id)) await GetOvertimeRequestsAsync();
        if (!_overtimeNameById.TryGetValue(id, out var name))
            throw new InvalidOperationException("Overtime request not found.");
        await SendAsync(HttpMethod.Post, $"api/ess/v1/overtime/{Uri.EscapeDataString(name)}/withdraw");
    }

    private OvertimeRequest MapOvertime(FrogOvertimeItem item)
    {
        var id = StableId(item.Name);
        _overtimeNameById[id] = item.Name;
        _ = DateTime.TryParse(item.Date, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date);
        return new OvertimeRequest
        {
            Id = id,
            Date = date,
            Hours = item.Hours,
            Reason = item.Reason ?? string.Empty,
            Status = ParseLeaveStatus(item.State),
            CreatedAt = date,
            ApproverName = item.Approver
        };
    }

    // ---------- Koreksi absensi ----------
    public async Task<IReadOnlyList<AttendanceCorrection>> GetCorrectionsAsync()
    {
        var res = await SendAsync<FrogCorrectionResponse>(HttpMethod.Get, "api/ess/v1/attendance/corrections");
        return res.Items.Select(MapCorrection).OrderByDescending(c => c.Date).ToList();
    }

    public async Task<AttendanceCorrection> SubmitCorrectionAsync(NewCorrectionRequest request)
    {
        var day = request.Date.Date;
        string? At(TimeSpan? t) => t is { } v ? day.Add(v).ToString("yyyy-MM-dd'T'HH:mm", CultureInfo.InvariantCulture) : null;

        var created = await SendAsync<FrogCorrectionItem>(
            HttpMethod.Post,
            "api/ess/v1/attendance/corrections",
            new
            {
                date = day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                correctionType = request.Type.ToServerValue(),
                checkIn = request.Type.NeedsCheckIn() ? At(request.CheckIn) : null,
                checkOut = request.Type.NeedsCheckOut() ? At(request.CheckOut) : null,
                reason = request.Reason,
                submit = true
            });
        return MapCorrection(created);
    }

    public async Task CancelCorrectionAsync(int id)
    {
        if (!_correctionNameById.ContainsKey(id)) await GetCorrectionsAsync();
        if (!_correctionNameById.TryGetValue(id, out var name))
            throw new InvalidOperationException("Attendance correction request not found.");
        await SendAsync(HttpMethod.Post, $"api/ess/v1/attendance/corrections/{Uri.EscapeDataString(name)}/withdraw");
    }

    private AttendanceCorrection MapCorrection(FrogCorrectionItem item)
    {
        var id = StableId(item.Name);
        _correctionNameById[id] = item.Name;
        _ = DateTime.TryParse(item.Date, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date);
        return new AttendanceCorrection
        {
            Id = id,
            Date = date,
            Type = CorrectionDisplay.FromServerValue(item.CorrectionType),
            RecordedCheckIn = ParseWallClock(item.RecordedCheckIn),
            RecordedCheckOut = ParseWallClock(item.RecordedCheckOut),
            RequestedCheckIn = ParseWallClock(item.CheckIn),
            RequestedCheckOut = ParseWallClock(item.CheckOut),
            Reason = item.Reason ?? string.Empty,
            Status = ParseLeaveStatus(item.State),
            ApproverName = item.Approver
        };
    }

    /// <summary>Waktu dinding dari "yyyy-MM-ddTHH:mm" atau timestamp ber-offset (offset dipertahankan sebagai jam dinding zona aplikasi).</summary>
    private static DateTime? ParseWallClock(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        return DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out var dto)
            ? dto.DateTime
            : null;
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
        var name = await ResolveLeaveNameAsync(leaveId, "Data persetujuan tidak ditemukan.");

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
        var name = await ResolveLeaveNameAsync(leaveId, "Data persetujuan tidak ditemukan.");

        await SendAsync(
            HttpMethod.Post,
            $"api/ess/v1/approvals/LeaveApplication/{Uri.EscapeDataString(name)}/approve",
            new { comment = note, action = (string?)null });

        return new LeaveRequest { Id = leaveId, Status = LeaveStatus.Approved, ApproverNote = note, DecidedAt = DateTime.Now };
    }

    public async Task<LeaveRequest> RejectLeaveAsync(int leaveId, string note)
    {
        var name = await ResolveLeaveNameAsync(leaveId, "Data persetujuan tidak ditemukan.");

        await SendAsync(
            HttpMethod.Post,
            $"api/ess/v1/approvals/LeaveApplication/{Uri.EscapeDataString(name)}/reject",
            new { comment = note, action = (string?)null });

        return new LeaveRequest { Id = leaveId, Status = LeaveStatus.Rejected, ApproverNote = note, DecidedAt = DateTime.Now };
    }

    // ---------- Klaim reimbursement (FrogFrame ESS: /expense-claims) ----------

    /// <summary>
    /// Backend tidak punya plafon tahunan (hanya batas per item, dicek server saat klaim dikirim),
    /// sehingga tidak ada kartu plafon di mode HTTP.
    /// </summary>
    public Task<IReadOnlyList<ClaimLimit>> GetClaimLimitsAsync() =>
        Task.FromResult<IReadOnlyList<ClaimLimit>>([]);

    public async Task<IReadOnlyList<Claim>> GetClaimsAsync()
    {
        var res = await SendAsync<FrogClaimsResponse>(HttpMethod.Get, "api/ess/v1/expense-claims");
        return res.Items.Select(c => MapClaim(c)).ToList();
    }

    public async Task<Claim> GetClaimAsync(int claimId)
    {
        var (name, isApproval) = await ResolveClaimAsync(claimId);
        Claim claim;
        FrogClaim data;

        if (isApproval)
        {
            var res = await SendAsync<FrogApprovalDetailResponse>(
                HttpMethod.Get, $"api/ess/v1/approvals/ExpenseClaim/{Uri.EscapeDataString(name)}");
            data = res.Details.ValueKind == JsonValueKind.Object
                ? res.Details.Deserialize<FrogClaim>(JsonOptions) ?? new FrogClaim { Name = name }
                : new FrogClaim { Name = name };
            claim = MapClaim(data, res.Summary);
        }
        else
        {
            data = await SendAsync<FrogClaim>(HttpMethod.Get, $"api/ess/v1/expense-claims/{Uri.EscapeDataString(name)}");
            claim = MapClaim(data);
        }

        // Bukti diunduh sekali di sini; tipe berkas ikut menentukan tampilan (gambar / PDF).
        _receiptCache.TryRemove(claimId, out _);
        if (data.Items.FirstOrDefault(i => !string.IsNullOrEmpty(i.ReceiptUrl))?.ReceiptUrl is { } url
            && await TryFetchReceiptAsync(url) is { } receipt)
        {
            _receiptCache[claimId] = receipt;
            claim.ReceiptContentType = receipt.ContentType;
            claim.ReceiptFileName = receipt.ContentType.Contains("pdf", StringComparison.OrdinalIgnoreCase) ? "bukti.pdf" : "bukti.jpg";
        }

        return claim;
    }

    public Task<byte[]> GetClaimReceiptAsync(int claimId) =>
        Task.FromResult(_receiptCache.TryGetValue(claimId, out var r) ? r.Data : Array.Empty<byte>());

    public async Task<Claim> SubmitClaimAsync(NewClaimRequest request, ReceiptFile receipt)
    {
        var types = await SendAsync<FrogClaimTypesResponse>(HttpMethod.Get, "api/ess/v1/expense-claims/types");
        var expenseType = ResolveExpenseType(request.Type, types.Items);

        using var uploadResponse = await SendRawAsync(
            HttpMethod.Post,
            "api/ess/v1/expense-claims/receipts",
            contentFactory: () =>
            {
                var file = new ByteArrayContent(receipt.Data);
                file.Headers.ContentType = MediaTypeHeaderValue.TryParse(receipt.ContentType, out var ct)
                    ? ct
                    : new MediaTypeHeaderValue("application/octet-stream");
                return new MultipartFormDataContent { { file, "file", receipt.FileName } };
            });
        var upload = await uploadResponse.Content.ReadFromJsonAsync<FrogReceiptUpload>(JsonOptions)
                     ?? throw new InvalidOperationException("Empty receipt upload response.");

        var description = request.Description.Trim();
        var created = await SendAsync<FrogClaim>(
            HttpMethod.Post,
            "api/ess/v1/expense-claims",
            new
            {
                purpose = description.Length > 140 ? description[..140] : description,
                submit = true,
                items = new[]
                {
                    new
                    {
                        expenseDate = request.ExpenseDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                        expenseType,
                        description,
                        amount = request.Amount,
                        receiptFileId = upload.FileId
                    }
                }
            });

        return MapClaim(created);
    }

    public async Task CancelClaimAsync(int claimId)
    {
        var (name, _) = await ResolveClaimAsync(claimId);
        await SendAsync(HttpMethod.Post, $"api/ess/v1/expense-claims/{Uri.EscapeDataString(name)}/withdraw");
    }

    // ---------- Persetujuan klaim (atasan) ----------
    public async Task<IReadOnlyList<Claim>> GetClaimApprovalsAsync(bool pendingOnly)
    {
        if (!pendingOnly)
            return [];

        var res = await SendAsync<FrogApprovalsResponse>(HttpMethod.Get, "api/ess/v1/approvals");
        return res.Items
            .Where(x => string.Equals(x.Doctype, "ExpenseClaim", StringComparison.OrdinalIgnoreCase))
            .Select(MapClaimApprovalItem)
            .ToList();
    }

    public async Task<Claim> ApproveClaimAsync(int claimId, string? note)
    {
        await DecideClaimAsync(claimId, "approve", note);
        return new Claim { Id = claimId, Status = ClaimStatus.Approved, ApproverNote = note, DecidedAt = DateTime.Now };
    }

    public async Task<Claim> RejectClaimAsync(int claimId, string note)
    {
        await DecideClaimAsync(claimId, "reject", note);
        return new Claim { Id = claimId, Status = ClaimStatus.Rejected, ApproverNote = note, DecidedAt = DateTime.Now };
    }

    private async Task DecideClaimAsync(int claimId, string decision, string? note)
    {
        var (name, _) = await ResolveClaimAsync(claimId, preferApproval: true);
        await SendAsync(
            HttpMethod.Post,
            $"api/ess/v1/approvals/ExpenseClaim/{Uri.EscapeDataString(name)}/{decision}",
            new { comment = note, action = (string?)null });
    }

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
            var reason = punch.Reasons.FirstOrDefault()?.Message ?? "Absensi ditolak server.";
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
                    new PayslipItem("Pendapatan Kotor", item.GrossEarnings),
                    new PayslipItem("PPh 21", item.Pph21, isDeduction: true)
                ]
            };

            list.Add(payslip);
        }

        return list;
    }

    /// <summary>Belum ada endpoint pengumuman di ESS v1.</summary>
    public Task<IReadOnlyList<Announcement>> GetAnnouncementsAsync() =>
        Task.FromResult<IReadOnlyList<Announcement>>([]);

    // ---------- Notifikasi & perangkat ----------
    public async Task<IReadOnlyList<AppNotification>> GetNotificationsAsync()
    {
        var res = await SendAsync<FrogNotificationsResponse>(HttpMethod.Get, "api/ess/v1/notifications?take=100");
        return res.Items.Select(MapNotification).ToList();
    }

    public async Task<int> GetUnreadNotificationCountAsync()
    {
        var res = await SendAsync<UnreadCountResponse>(HttpMethod.Get, "api/ess/v1/notifications/unread-count");
        return res.Count;
    }

    public async Task MarkNotificationReadAsync(int notificationId)
    {
        if (!_notificationGuidById.TryGetValue(notificationId, out var id))
            return; // daftar belum dimuat di sesi ini; badge akan dihitung ulang dari server

        await SendAsync(HttpMethod.Post, $"api/ess/v1/notifications/{id}/read");
    }

    public Task MarkAllNotificationsReadAsync() =>
        SendAsync(HttpMethod.Post, "api/ess/v1/notifications/read-all");

    public Task RegisterDeviceAsync(DeviceRegistration registration) =>
        SendAsync(
            HttpMethod.Post,
            "api/ess/v1/devices",
            new
            {
                token = registration.Token,
                platform = registration.Platform.ToLowerInvariant(),
                appVersion = registration.AppVersion,
                deviceModel = registration.DeviceModel
            });

    public Task UnregisterDeviceAsync(string token) =>
        SendAsync(HttpMethod.Delete, $"api/ess/v1/devices/{Uri.EscapeDataString(token)}");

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

    /// <summary>Sisa umur access token di bawah ini memicu refresh proaktif sebelum request dikirim.</summary>
    private static readonly TimeSpan RefreshMargin = TimeSpan.FromMinutes(5);

    private readonly SemaphoreSlim _refreshLock = new(1, 1);

    private async Task<HttpResponseMessage> SendRawAsync(
        HttpMethod method,
        string url,
        object? body = null,
        bool allow422Punch = false,
        Func<HttpContent>? contentFactory = null)
    {
        // Endpoint auth (login) tidak pernah memakai sesi lama
        var useSession = !url.StartsWith("api/auth/", StringComparison.OrdinalIgnoreCase);

        // Refresh proaktif: access token hampir/sudah habis dan ada refresh token
        if (useSession && _session.CanRefresh && _session.IsAccessTokenExpiring(RefreshMargin))
            await RefreshAccessTokenAsync(_session.Token);

        var sentWith = useSession ? _session.Token : null;
        var response = await SendOnceAsync(method, url, body, contentFactory, sentWith);

        // Server menolak token (mis. jam perangkat tidak sinkron): refresh sekali lalu ulangi request yang sama
        if (useSession && response.StatusCode == HttpStatusCode.Unauthorized && _session.CanRefresh)
        {
            response.Dispose();
            await RefreshAccessTokenAsync(sentWith);
            response = await SendOnceAsync(method, url, body, contentFactory, _session.Token);
        }

        if (response.StatusCode == HttpStatusCode.Unauthorized)
        {
            response.Dispose();
            throw new UnauthorizedAccessException("Session invalid.");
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

    private async Task<HttpResponseMessage> SendOnceAsync(HttpMethod method, string url, object? body, Func<HttpContent>? contentFactory, string? token)
    {
        using var request = new HttpRequestMessage(method, url);

        if (!string.IsNullOrEmpty(token))
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        if (contentFactory is not null)
            request.Content = contentFactory();
        else if (body is not null)
            request.Content = JsonContent.Create(body, options: JsonOptions);

        return await _http.SendAsync(request);
    }

    /// <summary>
    /// Menukar refresh token dengan pasangan token baru (POST api/auth/refresh). Hanya satu refresh berjalan pada satu waktu:
    /// refresh token dirotasi server, jadi memakainya dua kali akan gagal. Pemanggil yang menunggu lock memakai hasil
    /// refresh yang sudah dilakukan (token sesi berbeda dari <paramref name="staleToken"/>).
    /// Gagal karena 400/401 → <see cref="UnauthorizedAccessException"/> (sesi berakhir). Gagal karena jaringan/server → exception
    /// biasa, sesi tetap tersimpan sehingga pengguna tidak dipaksa login ulang.
    /// </summary>
    private async Task RefreshAccessTokenAsync(string? staleToken)
    {
        await _refreshLock.WaitAsync();
        try
        {
            if (_session.Token != staleToken)
                return; // sudah diperbarui oleh request lain

            var refreshToken = _session.RefreshToken;
            if (string.IsNullOrEmpty(refreshToken))
                throw new UnauthorizedAccessException("Session invalid.");

            using var request = new HttpRequestMessage(HttpMethod.Post, "api/auth/refresh")
            {
                Content = JsonContent.Create(new { refreshToken }, options: JsonOptions)
            };
            using var response = await _http.SendAsync(request);

            if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.BadRequest)
                throw new UnauthorizedAccessException("Session expired.");

            if (!response.IsSuccessStatusCode)
                throw new InvalidOperationException(
                    await TryReadErrorAsync(response) ?? $"Gagal memperbarui sesi ({(int)response.StatusCode}).");

            var login = await response.Content.ReadFromJsonAsync<FrogLoginResponse>(JsonOptions)
                        ?? throw new InvalidOperationException("Empty refresh response.");

            await _session.UpdateTokensAsync(
                login.AccessToken,
                login.RefreshToken,
                DateTime.UtcNow.AddSeconds(login.ExpiresIn > 0 ? login.ExpiresIn : 3600));
        }
        finally
        {
            _refreshLock.Release();
        }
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

    private static int StableId(string key) => EssIds.Stable(key);

    // ---------- Pemetaan klaim, notifikasi, dan resolusi nama ----------

    /// <summary>
    /// Nama dokumen dari Id. Peta terisi saat daftar dimuat; setelah ketukan push pada cold start peta masih kosong,
    /// sehingga daftar dimuat ulang sekali untuk mengisinya.
    /// </summary>
    private async Task<string> ResolveLeaveNameAsync(int id, string notFoundMessage)
    {
        if (_leaveNameById.TryGetValue(id, out var name)) return name;

        await GetApprovalsAsync(pendingOnly: true);
        if (!_leaveNameById.ContainsKey(id)) await GetLeaveRequestsAsync();
        return _leaveNameById.TryGetValue(id, out name) ? name : throw new InvalidOperationException(notFoundMessage);
    }

    private async Task<(string Name, bool IsApproval)> ResolveClaimAsync(int id, bool preferApproval = false)
    {
        if (!TryGetClaim(id, out var found))
        {
            // Urutan memuat: inbox atasan lebih dulu untuk ketukan "claim_approval", klaim sendiri untuk lainnya.
            if (preferApproval) { await GetClaimApprovalsAsync(true); if (!TryGetClaim(id, out found)) await GetClaimsAsync(); }
            else { await GetClaimsAsync(); if (!TryGetClaim(id, out found)) await GetClaimApprovalsAsync(true); }
            if (!TryGetClaim(id, out found))
                throw new InvalidOperationException("Claim not found.");
        }
        return found;
    }

    private bool TryGetClaim(int id, out (string Name, bool IsApproval) found)
    {
        if (_claimNameById.TryGetValue(id, out var name))
        {
            found = (name, _claimIsApproval.TryGetValue(id, out var approval) && approval);
            return true;
        }
        found = default;
        return false;
    }

    private async Task<(byte[] Data, string ContentType)?> TryFetchReceiptAsync(string receiptUrl)
    {
        try
        {
            using var response = await SendRawAsync(HttpMethod.Get, receiptUrl.TrimStart('/'));
            var data = await response.Content.ReadAsByteArrayAsync();
            var contentType = response.Content.Headers.ContentType?.MediaType ?? "image/jpeg";
            return data.Length == 0 ? null : (data, contentType);
        }
        catch (InvalidOperationException)
        {
            return null; // bukti tidak dapat dibuka: detail klaim tetap tampil tanpa lampiran
        }
    }

    private Claim MapClaim(FrogClaim c, FrogApprovalItem? approval = null)
    {
        var id = StableId(c.Name);
        _claimNameById[id] = c.Name;
        _claimIsApproval[id] = approval is not null;

        var first = c.Items.FirstOrDefault();
        var status = approval is not null ? ClaimStatus.Pending : ToClaimStatus(c.State, c.PaymentStatus);
        var decidedAt = status is ClaimStatus.Pending ? (DateTime?)null : c.Modified?.LocalDateTime;
        var me = _session.Employee;

        var description = string.IsNullOrWhiteSpace(c.Purpose) ? first?.Description ?? string.Empty : c.Purpose;
        if (c.Items.Count > 1) description += $" ({c.Items.Count} biaya)";

        return new Claim
        {
            Id = id,
            EmployeeId = approval is not null ? StableId(approval.Employee ?? string.Empty) : me?.Id ?? 0,
            EmployeeName = approval is not null ? approval.EmployeeName ?? approval.Employee ?? string.Empty : me?.FullName ?? string.Empty,
            EmployeeNo = approval is not null ? approval.Employee ?? string.Empty : me?.EmployeeNo ?? string.Empty,
            EmployeePosition = approval is not null ? string.Empty : me?.Position ?? string.Empty,
            Type = ToClaimType(first?.ExpenseType),
            ExpenseDate = DateTime.TryParse(first?.ExpenseDate ?? c.PostingDate, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date : DateTime.Today,
            Amount = c.TotalClaimed,
            Description = description,
            ReceiptFileName = first?.Receipt ?? string.Empty,
            Status = status,
            CreatedAt = c.Created?.LocalDateTime ?? DateTime.Now,
            ApproverName = c.Approver,
            DecidedAt = decidedAt,
            PaidAt = status == ClaimStatus.Paid ? decidedAt : null
        };
    }

    private Claim MapClaimApprovalItem(FrogApprovalItem item)
    {
        var id = StableId(item.Name);
        _claimNameById[id] = item.Name;
        _claimIsApproval[id] = true;

        return new Claim
        {
            Id = id,
            EmployeeId = StableId(item.Employee ?? string.Empty),
            EmployeeNo = item.Employee ?? string.Empty,
            EmployeeName = item.EmployeeName ?? item.Employee ?? string.Empty,
            Type = ClaimType.Other,
            Amount = item.Amount ?? 0,
            Description = item.Reason ?? item.Title ?? string.Empty,
            Status = ClaimStatus.Pending,
            CreatedAt = item.SubmittedAt?.LocalDateTime ?? DateTime.Now
        };
    }

    private static ClaimStatus ToClaimStatus(string? state, string? paymentStatus) => state switch
    {
        "Approved" => string.Equals(paymentStatus, "Paid", StringComparison.OrdinalIgnoreCase) ? ClaimStatus.Paid : ClaimStatus.Approved,
        "Rejected" => ClaimStatus.Rejected,
        "Cancelled" => ClaimStatus.Cancelled,
        _ => ClaimStatus.Pending // Draft, Pending Project Approval, Pending Manager, Pending Finance Review
    };

    // Jenis biaya di server adalah master data bebas; aplikasi punya lima jenis tetap. Pencocokan lewat nama/kata kunci.
    private static readonly (ClaimType Type, string[] Keys)[] ClaimTypeKeys =
    [
        (ClaimType.Medical, ["rawat", "medical", "kesehatan", "berobat", "obat"]),
        (ClaimType.Optical, ["kacamata", "optical", "optik"]),
        (ClaimType.Training, ["pelatihan", "training", "sertifikasi", "certification"]),
        (ClaimType.BusinessTravel, ["perjalanan", "travel", "transport", "dinas"]),
    ];

    private static readonly string[] OtherClaimTypeNames = ["other", "others", "lainnya", "lain-lain", "lain lain", "miscellaneous"];

    private static ClaimType ToClaimType(string? expenseType)
    {
        if (string.IsNullOrWhiteSpace(expenseType)) return ClaimType.Other;
        var name = expenseType.ToLowerInvariant();
        foreach (var (type, keys) in ClaimTypeKeys)
            if (keys.Any(name.Contains)) return type;
        return ClaimType.Other;
    }

    private static string ResolveExpenseType(ClaimType type, IReadOnlyList<FrogClaimTypeItem> available)
    {
        var display = type.ToDisplayName();
        var match = available.FirstOrDefault(t =>
                        string.Equals(t.Name, display, StringComparison.OrdinalIgnoreCase)
                        || string.Equals(t.Name, type.ToString(), StringComparison.OrdinalIgnoreCase))
                    ?? available.FirstOrDefault(t => type == ClaimType.Other
                        ? OtherClaimTypeNames.Contains(t.Name.ToLowerInvariant())
                        : ToClaimType(t.Name) == type);

        return match?.Name ?? throw new InvalidOperationException(
            $"Jenis biaya \"{display}\" belum tersedia di server" +
            (available.Count > 0 ? $" (tersedia: {string.Join(", ", available.Select(t => t.Name))})." : ".") +
            " Hubungi HR atau Finance.");
    }

    private AppNotification MapNotification(FrogNotificationItem n)
    {
        var id = StableId(n.Id.ToString("N"));
        _notificationGuidById[id] = n.Id;

        return new AppNotification
        {
            Id = id,
            Type = n.Type switch
            {
                NotificationTypes.LeaveDecided or NotificationTypes.LeaveToApprove
                    or NotificationTypes.ClaimDecided or NotificationTypes.ClaimToApprove => n.Type,
                _ => NotificationTypes.General // "approval" (jenis permintaan lain) dan "info"
            },
            RefId = n.DocName, // nama dokumen; NotificationRouter mengubahnya menjadi Id (EssIds.FromRef)
            Title = n.Subject,
            Body = n.Body,
            CreatedAt = n.At.LocalDateTime,
            IsRead = n.Read
        };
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

    private sealed class FrogOvertimeResponse
    {
        public List<FrogOvertimeItem> Items { get; set; } = [];
    }

    private sealed class FrogOvertimeItem
    {
        public string Name { get; set; } = string.Empty;
        public string? Date { get; set; }
        public decimal Hours { get; set; }
        public string? Reason { get; set; }
        public string? Approver { get; set; }
        public string? State { get; set; }
    }

    private sealed class FrogCorrectionResponse
    {
        public List<FrogCorrectionItem> Items { get; set; } = [];
    }

    private sealed class FrogCorrectionItem
    {
        public string Name { get; set; } = string.Empty;
        public string? Date { get; set; }
        public string? CorrectionType { get; set; }
        public string? RecordedCheckIn { get; set; }
        public string? RecordedCheckOut { get; set; }
        public string? CheckIn { get; set; }
        public string? CheckOut { get; set; }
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
        public decimal? Amount { get; set; }
        public string? State { get; set; }
        public DateTimeOffset? SubmittedAt { get; set; }
    }

    private sealed class FrogApprovalDetailResponse
    {
        public FrogApprovalItem Summary { get; set; } = new();
        public JsonElement Details { get; set; }
    }
    private sealed class FrogClaimsResponse
    {
        public List<FrogClaim> Items { get; set; } = [];
    }

    private sealed class FrogClaim
    {
        public string Name { get; set; } = string.Empty;
        public string? Purpose { get; set; }
        public string? PostingDate { get; set; }
        public decimal TotalClaimed { get; set; }
        public string? Approver { get; set; }
        public string? PaymentStatus { get; set; }
        public string? State { get; set; }
        public DateTimeOffset? Created { get; set; }
        public DateTimeOffset? Modified { get; set; }
        public List<FrogClaimItem> Items { get; set; } = [];
    }

    private sealed class FrogClaimItem
    {
        public string? ExpenseDate { get; set; }
        public string? ExpenseType { get; set; }
        public string? Description { get; set; }
        public decimal Amount { get; set; }
        public string? Receipt { get; set; }
        public string? ReceiptUrl { get; set; }
    }

    private sealed class FrogClaimTypesResponse
    {
        public List<FrogClaimTypeItem> Items { get; set; } = [];
    }

    private sealed class FrogClaimTypeItem
    {
        public string Name { get; set; } = string.Empty;
    }

    private sealed class FrogReceiptUpload
    {
        public string FileId { get; set; } = string.Empty;
    }

    private sealed class FrogNotificationsResponse
    {
        public List<FrogNotificationItem> Items { get; set; } = [];
    }

    private sealed class FrogNotificationItem
    {
        public Guid Id { get; set; }
        public string Subject { get; set; } = string.Empty;
        public string Body { get; set; } = string.Empty;
        public string? DocName { get; set; }
        public DateTimeOffset At { get; set; }
        public bool Read { get; set; }
        public string Type { get; set; } = string.Empty;
    }
}
