using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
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
    private readonly ConcurrentDictionary<int, string> _announcementNameById = new();
    private readonly ConcurrentDictionary<int, string> _payslipNameById = new();
    private readonly ConcurrentDictionary<int, (string Doctype, string Name)> _otherById = new();
    private readonly ConcurrentDictionary<int, string> _swapNameById = new();
    private readonly ConcurrentDictionary<int, string> _overtimeNameById = new();
    private readonly ConcurrentDictionary<int, string> _correctionNameById = new();
    private readonly ConcurrentDictionary<int, bool> _claimIsApproval = new();
    private readonly ConcurrentDictionary<int, Guid> _notificationGuidById = new();
    private readonly ConcurrentDictionary<int, (byte[] Data, string ContentType)> _receiptCache = new();
    private readonly ConcurrentDictionary<string, byte[]> _photoCache = new(StringComparer.Ordinal);
    private static readonly TimeSpan PhotoCacheTtl = TimeSpan.FromHours(24);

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
        _photoRequired = me.Attendance?.RequirePhoto ?? false;
        var home = await TryGetHomeAsync();
        return MapEmployee(me, home, null);
    }

    public async Task<SubordinatesPage> GetSubordinatesAsync(string? search = null, int skip = 0, int take = 10, bool includeInactive = false)
    {
        var url = $"api/ess/v1/subordinates?skip={Math.Max(0, skip)}&take={Math.Clamp(take, 1, 100)}";
        if (!string.IsNullOrWhiteSpace(search))
            url += $"&search={Uri.EscapeDataString(search.Trim())}";
        if (includeInactive)
            url += "&includeInactive=true";

        var res = await SendAsync<FrogSubordinatesResponse>(HttpMethod.Get, url);
        var items = res.Items.Select(i => new Subordinate
        {
            Employee = i.Employee,
            FullName = i.FullName,
            PreferredName = i.PreferredName,
            JobTitle = i.JobTitle,
            Position = i.Position,
            OrganizationUnit = i.OrganizationUnit,
            Company = i.Company,
            Location = i.Location,
            Status = i.Status,
            WorkEmail = i.WorkEmail,
            Mobile = i.Mobile,
            ReportsTo = i.ReportsTo,
            PhotoUrl = i.PhotoUrl
        }).ToList();

        return new SubordinatesPage(res.Total, res.Skip, res.Take, res.HasMore, items);
    }

    public async Task<WhoIsAwayPage> GetWhoIsAwayAsync(string scope = "today", string? search = null, int skip = 0, int? take = null)
    {
        var normalizedScope = string.Equals(scope?.Trim(), "upcoming", StringComparison.OrdinalIgnoreCase) ? "upcoming" : "today";
        var url = $"api/ess/v1/who-is-away?scope={normalizedScope}&skip={Math.Max(0, skip)}";
        if (take is { } t)
            url += $"&take={Math.Clamp(t, 1, 100)}";
        if (!string.IsNullOrWhiteSpace(search))
            url += $"&search={Uri.EscapeDataString(search.Trim())}";

        var res = await SendAsync<FrogWhoIsAwayResponse>(HttpMethod.Get, url);
        var items = res.Items.Select(i => new WhoIsAwayItem
        {
            Employee = i.Employee,
            FullName = i.FullName,
            Position = i.Position,
            Kind = i.Kind,
            Detail = i.Detail,
            From = i.From,
            To = i.To,
            HalfDay = i.HalfDay,
            PhotoUrl = i.PhotoUrl
        }).ToList();

        return new WhoIsAwayPage(res.Date, res.Scope, res.CompanyWide, res.Total, res.Skip, res.Take, res.HasMore, items);
    }

    public async Task<byte[]?> GetEmployeePhotoAsync(string? photoUrl)
    {
        if (string.IsNullOrWhiteSpace(photoUrl) || !Uri.TryCreate(_http.BaseAddress, photoUrl, out var photoUri))
            return null;

        var baseUri = _http.BaseAddress!;
        if (!string.Equals(photoUri.Scheme, baseUri.Scheme, StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(photoUri.Authority, baseUri.Authority, StringComparison.OrdinalIgnoreCase))
            return null;

        var relativeUrl = photoUri.GetComponents(UriComponents.PathAndQuery, UriFormat.UriEscaped);
        if (string.IsNullOrEmpty(relativeUrl)) return null;

        if (_photoCache.TryGetValue(relativeUrl, out var cached))
            return cached;

        var cacheFile = GetPhotoCachePath(relativeUrl);
        if (File.Exists(cacheFile) && File.GetLastWriteTimeUtc(cacheFile) > DateTime.UtcNow - PhotoCacheTtl)
        {
            var diskBytes = await File.ReadAllBytesAsync(cacheFile);
            if (diskBytes.Length > 0)
            {
                _photoCache[relativeUrl] = diskBytes;
                return diskBytes;
            }
        }

        try
        {
            using var response = await SendRawAsync(HttpMethod.Get, relativeUrl);
            var contentType = response.Content.Headers.ContentType?.MediaType;
            if (contentType is not null &&
                !contentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(contentType, "application/octet-stream", StringComparison.OrdinalIgnoreCase))
                return null;

            var data = await response.Content.ReadAsByteArrayAsync();
            if (data.Length == 0) return null;

            _photoCache[relativeUrl] = data;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(cacheFile)!);
                await File.WriteAllBytesAsync(cacheFile, data);
            }
            catch (IOException)
            {
                // Ignore disk cache write failures; in-memory cache still holds the photo.
            }
            return data;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or InvalidOperationException)
        {
            return null;
        }
    }

    private static string GetPhotoCachePath(string relativeUrl)
    {
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(relativeUrl)));
        return Path.Combine(FileSystem.CacheDirectory, "photo-cache", $"{hash}.bin");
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
                dayType = request.DayType.ToServerValue(),
                reason = request.Reason,
                submit = true
            });
        return MapOvertime(created);
    }

    public async Task CancelOvertimeRequestAsync(int id)
    {
        if (!_overtimeNameById.ContainsKey(id)) await GetOvertimeRequestsAsync();
        if (!_overtimeNameById.TryGetValue(id, out var name))
            throw new InvalidOperationException("Pengajuan lembur tidak ditemukan.");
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

    // ---------- Sasaran (OKR) ----------
    public async Task<IReadOnlyList<Goal>> GetGoalsAsync(GoalScope scope, string? period = null)
    {
        var url = $"api/ess/v1/goals?scope={scope.ToServerValue()}";
        if (!string.IsNullOrWhiteSpace(period)) url += $"&period={Uri.EscapeDataString(period)}";
        var res = await SendAsync<FrogGoalsResponse>(HttpMethod.Get, url);
        return res.Items.Select(i => MapGoal(i, scope == GoalScope.Mine)).ToList();
    }

    public async Task<Goal> GetGoalAsync(string name) =>
        MapGoal(await SendAsync<FrogGoalItem>(HttpMethod.Get, $"api/ess/v1/goals/{Uri.EscapeDataString(name)}"), false);

    public async Task<Goal> CheckInGoalAsync(string name, int keyResultIndex, GoalCheckIn checkIn) =>
        MapGoal(await SendAsync<FrogGoalItem>(
            HttpMethod.Put,
            $"api/ess/v1/goals/{Uri.EscapeDataString(name)}/key-results/{keyResultIndex}",
            new { currentValue = checkIn.CurrentValue, isDone = checkIn.IsDone, confidence = checkIn.Confidence, latestUpdate = checkIn.LatestUpdate }),
            true);

    private static Goal MapGoal(FrogGoalItem i, bool isMine) => new()
    {
        Name = i.Name,
        Title = i.Title ?? string.Empty,
        Description = i.Description ?? string.Empty,
        Period = i.Period ?? string.Empty,
        Level = i.Level ?? string.Empty,
        Status = i.Status ?? string.Empty,
        Progress = i.ProgressPercent,
        EmployeeName = i.EmployeeName ?? string.Empty,
        StartDate = TryParseDate(i.StartDate),
        EndDate = TryParseDate(i.EndDate),
        ParentTitle = i.Parent?.Title,
        IsMine = isMine,
        KeyResults = (i.KeyResults ?? []).Select(k => new GoalKeyResult
        {
            Index = k.Index,
            Description = k.Description ?? string.Empty,
            Direction = k.Direction ?? "Increase",
            StartValue = k.StartValue,
            TargetValue = k.TargetValue,
            CurrentValue = k.CurrentValue,
            Unit = k.Uom ?? string.Empty,
            IsDone = k.IsDone,
            Weight = k.Weight,
            Progress = k.ProgressPercent,
            Confidence = k.Confidence ?? "On track",
            LatestUpdate = k.LatestUpdate ?? string.Empty
        }).ToList()
    };

    // ---------- Perubahan biodata ----------
    public async Task<IReadOnlyList<BiodataCategory>> GetBiodataAsync()
    {
        var res = await SendAsync<FrogBiodataResponse>(HttpMethod.Get, "api/ess/v1/profile/biodata");
        return res.Categories.Select(c => new BiodataCategory
        {
            Name = c.Category,
            AttachmentRequired = c.AttachmentRequired,
            Fields = c.Fields.Select(f => new BiodataField
            {
                Field = f.Field,
                Label = f.Label ?? f.Field,
                Type = f.Type ?? "Data",
                Options = f.Options ?? [],
                CurrentValue = f.Type == "Table" ? string.Empty : JsonScalarText(f.Value)
            }).ToList()
        }).ToList();
    }

    private static string JsonScalarText(JsonElement? value) => value is { ValueKind: not (JsonValueKind.Null or JsonValueKind.Undefined) } v
        ? v.ValueKind == JsonValueKind.String ? v.GetString() ?? string.Empty : v.ToString()
        : string.Empty;

    public async Task<IReadOnlyList<BiodataChangeRequest>> GetBiodataChangeRequestsAsync()
    {
        var res = await SendAsync<FrogBiodataRequestsResponse>(HttpMethod.Get, "api/ess/v1/profile/change-requests");
        return res.Items.Select(MapBiodataRequest).OrderByDescending(r => r.CreatedAt).ToList();
    }

    public async Task<BiodataChangeRequest> SubmitBiodataChangeAsync(NewBiodataChangeRequest request)
    {
        string? attachmentId = null;
        if (request.Attachment is { } file)
        {
            using var upload = await SendRawAsync(
                HttpMethod.Post,
                "api/ess/v1/files/BiodataChangeRequest/attachment",
                contentFactory: () =>
                {
                    var bytes = new ByteArrayContent(file.Data);
                    bytes.Headers.ContentType = MediaTypeHeaderValue.TryParse(file.ContentType, out var ct)
                        ? ct
                        : new MediaTypeHeaderValue("application/octet-stream");
                    return new MultipartFormDataContent { { bytes, "file", file.FileName } };
                });
            attachmentId = (await upload.Content.ReadFromJsonAsync<FrogReceiptUpload>(JsonOptions))?.FileId
                           ?? throw new InvalidOperationException("Respons unggah lampiran kosong.");
        }

        var created = await SendAsync<FrogBiodataRequestItem>(
            HttpMethod.Post,
            "api/ess/v1/profile/change-requests",
            new
            {
                category = request.Category,
                changes = request.Changes,
                reason = request.Reason,
                attachmentFileId = attachmentId,
                submit = true
            });
        return MapBiodataRequest(created);
    }

    public Task WithdrawBiodataChangeAsync(string name) =>
        SendAsync(HttpMethod.Post, $"api/ess/v1/profile/change-requests/{Uri.EscapeDataString(name)}/withdraw");

    private static BiodataChangeRequest MapBiodataRequest(FrogBiodataRequestItem i) => new()
    {
        Name = i.Name,
        Category = i.Category ?? string.Empty,
        Reason = i.Reason ?? string.Empty,
        Status = ParseLeaveStatus(i.State),
        CreatedAt = ParseWallClock(i.Created),
        Changes = (i.Changes ?? []).Select(c => new BiodataChange
        {
            Label = c.Label ?? c.Field ?? string.Empty,
            CurrentValue = c.CurrentValue ?? string.Empty,
            NewValue = c.NewValue ?? string.Empty
        }).ToList()
    };

    // ---------- Feedback 360 ----------
    public async Task<IReadOnlyList<FeedbackRequest>> GetFeedbackRequestsAsync()
    {
        var res = await SendAsync<FrogFeedbackRequestsResponse>(HttpMethod.Get, "api/ess/v1/feedback/requests");
        return res.Items.Select(MapFeedbackRequest).ToList();
    }

    public async Task<FeedbackForm> GetFeedbackFormAsync(string name) =>
        MapFeedbackForm(await SendAsync<FrogFeedbackItem>(HttpMethod.Get, $"api/ess/v1/feedback/requests/{Uri.EscapeDataString(name)}"));

    public async Task<FeedbackForm> SaveFeedbackAsync(
        string name, IReadOnlyList<FeedbackAnswerInput> answers, string? overallComment, bool submit)
    {
        var saved = await SendAsync<FrogFeedbackItem>(
            HttpMethod.Put,
            $"api/ess/v1/feedback/requests/{Uri.EscapeDataString(name)}",
            new
            {
                answers = answers.Select(a => new { questionNo = a.QuestionNo, score = a.Score, comment = a.Comment }),
                overallComment,
                submit
            });
        return MapFeedbackForm(saved);
    }

    public async Task<IReadOnlyList<FeedbackResult>> GetFeedbackResultsAsync()
    {
        var res = await SendAsync<FrogFeedbackResultsResponse>(HttpMethod.Get, "api/ess/v1/feedback/results");
        return res.Items.Select(r => new FeedbackResult
        {
            Name = r.Name,
            Cycle = r.Cycle ?? string.Empty,
            ClosedAt = ParseWallClock(r.ClosedAt),
            Responses = r.Responses,
            OverallSelf = r.Overall?.Self,
            OverallManager = r.Overall?.Manager,
            OverallOthers = r.Overall?.Others,
            Notes = r.Notes ?? string.Empty,
            Comments = r.Comments ?? string.Empty,
            Questions = r.Questions.Select(q => new FeedbackQuestionResult
            {
                QuestionNo = q.QuestionNo, Question = q.Question ?? string.Empty, Competency = q.Competency ?? string.Empty,
                Self = q.Self, Manager = q.Manager, Peers = q.Peers, DirectReports = q.DirectReports,
                InternalCustomers = q.InternalCustomers, Others = q.Others, Gap = q.Gap
            }).ToList()
        }).OrderByDescending(r => r.ClosedAt).ToList();
    }

    private static DateTime? TryParseDate(string? value) =>
        DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d.Date : null;

    private static FeedbackRequest MapFeedbackRequest(FrogFeedbackItem i) => new()
    {
        Name = i.Name,
        SubjectName = i.Employee ?? string.Empty,
        Relationship = i.Relationship ?? string.Empty,
        DueDate = TryParseDate(i.DueDate),
        Submitted = i.Submitted,
        SubmittedAt = ParseWallClock(i.SubmittedAt)
    };

    private static FeedbackForm MapFeedbackForm(FrogFeedbackItem i) => new()
    {
        Request = MapFeedbackRequest(i),
        Instructions = i.Instructions ?? string.Empty,
        OverallComment = i.OverallComment ?? string.Empty,
        Questions = (i.Answers ?? []).Select(a => new FeedbackQuestion
        {
            QuestionNo = a.QuestionNo,
            Question = a.Question ?? string.Empty,
            Competency = a.Competency ?? string.Empty,
            IsRating = string.Equals(a.AnswerType, "Rating", StringComparison.OrdinalIgnoreCase),
            Required = a.Required,
            Score = a.Score,
            Comment = a.Comment ?? string.Empty
        }).ToList()
    };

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

        string? attachmentId = null;
        if (request.Attachment is { } file)
        {
            using var upload = await SendRawAsync(
                HttpMethod.Post,
                "api/ess/v1/files/AttendanceCorrection/attachment",
                contentFactory: () =>
                {
                    var bytes = new ByteArrayContent(file.Data);
                    bytes.Headers.ContentType = MediaTypeHeaderValue.TryParse(file.ContentType, out var ct)
                        ? ct
                        : new MediaTypeHeaderValue("application/octet-stream");
                    return new MultipartFormDataContent { { bytes, "file", file.FileName } };
                });
            attachmentId = (await upload.Content.ReadFromJsonAsync<FrogReceiptUpload>(JsonOptions))?.FileId
                           ?? throw new InvalidOperationException("Respons unggah lampiran kosong.");
        }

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
                attachmentFileId = attachmentId,
                submit = true
            });
        return MapCorrection(created);
    }

    public async Task CancelCorrectionAsync(int id)
    {
        if (!_correctionNameById.ContainsKey(id)) await GetCorrectionsAsync();
        if (!_correctionNameById.TryGetValue(id, out var name))
            throw new InvalidOperationException("Pengajuan koreksi tidak ditemukan.");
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

    // ---------- Persetujuan lain (lembur, koreksi, tukar shift, dsb.) ----------
    private static readonly Dictionary<string, string> OtherTypeNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ["OvertimeRequest"] = "Lembur",
        ["AttendanceCorrection"] = "Koreksi Absensi",
        ["ShiftSwapRequest"] = "Tukar Shift",
        ["FaceRegistration"] = "Registrasi Wajah",
        ["BiodataChangeRequest"] = "Perubahan Biodata",
        ["EmployeeAdvance"] = "Uang Muka"
    };

    public async Task<IReadOnlyList<OtherApproval>> GetOtherApprovalsAsync(bool pendingOnly)
    {
        var res = await SendAsync<FrogApprovalsResponse>(HttpMethod.Get, pendingOnly ? "api/ess/v1/approvals" : "api/ess/v1/approvals/history");
        return res.Items
            .Where(x => !string.Equals(x.Doctype, "LeaveApplication", StringComparison.OrdinalIgnoreCase)
                        && !string.Equals(x.Doctype, "ExpenseClaim", StringComparison.OrdinalIgnoreCase))
            .Select(MapOtherApproval)
            .Where(a => pendingOnly || a.Status != LeaveStatus.Pending)
            .ToList();
    }

    public async Task<OtherApproval> GetOtherApprovalAsync(int id)
    {
        var (doctype, name) = await ResolveOtherAsync(id);
        var res = await SendAsync<FrogApprovalDetailResponse>(
            HttpMethod.Get, $"api/ess/v1/approvals/{Uri.EscapeDataString(doctype)}/{Uri.EscapeDataString(name)}");
        var item = MapOtherApproval(res.Summary);
        item.Details = FlattenDetails(res.Details);
        return item;
    }

    public async Task DecideOtherApprovalAsync(int id, bool approve, string? note)
    {
        var (doctype, name) = await ResolveOtherAsync(id);
        await SendAsync(
            HttpMethod.Post,
            $"api/ess/v1/approvals/{Uri.EscapeDataString(doctype)}/{Uri.EscapeDataString(name)}/{(approve ? "approve" : "reject")}",
            new { comment = note, action = (string?)null });
    }

    private async Task<(string Doctype, string Name)> ResolveOtherAsync(int id)
    {
        if (!_otherById.ContainsKey(id)) await GetOtherApprovalsAsync(pendingOnly: true);
        return _otherById.TryGetValue(id, out var found)
            ? found
            : throw new InvalidOperationException("Pengajuan tidak ditemukan atau sudah diputuskan.");
    }

    private OtherApproval MapOtherApproval(FrogApprovalItem item)
    {
        var id = StableId($"{item.Doctype}/{item.Name}");
        _otherById[id] = (item.Doctype, item.Name);
        return new OtherApproval
        {
            Id = id,
            Doctype = item.Doctype,
            DocName = item.Name,
            TypeName = OtherTypeNames.TryGetValue(item.Doctype, out var label) ? label : item.Doctype,
            EmployeeName = item.EmployeeName ?? item.Employee ?? string.Empty,
            Title = item.Title ?? item.Name,
            Reason = item.Reason ?? string.Empty,
            Status = ParseOtherStatus(item.State),
            StateText = item.State,
            CreatedAt = item.SubmittedAt?.LocalDateTime ?? DateTime.Now
        };
    }

    /// <summary>Status generik dari nama state workflow (nama state berbeda per dokumen).</summary>
    private static LeaveStatus ParseOtherStatus(string? state)
    {
        var s = (state ?? string.Empty).ToLowerInvariant();
        if (s.Contains("reject") || s.Contains("decline")) return LeaveStatus.Rejected;
        if (s.Contains("cancel") || s.Contains("withdraw")) return LeaveStatus.Cancelled;
        if (s.Length == 0 || s.StartsWith("pending") || s.StartsWith("draft") || s.StartsWith("awaiting")) return LeaveStatus.Pending;
        return LeaveStatus.Approved;
    }

    /// <summary>Meratakan objek detail dari server menjadi baris label/nilai (satu tingkat ke dalam; nilai kosong dilewati).</summary>
    private static List<DetailLine> FlattenDetails(JsonElement details)
    {
        var lines = new List<DetailLine>();
        void Walk(JsonElement el, int depth)
        {
            if (el.ValueKind != JsonValueKind.Object) return;
            foreach (var prop in el.EnumerateObject())
            {
                switch (prop.Value.ValueKind)
                {
                    case JsonValueKind.Object when depth < 1:
                        Walk(prop.Value, depth + 1);
                        break;
                    case JsonValueKind.String:
                    case JsonValueKind.Number:
                    case JsonValueKind.True:
                    case JsonValueKind.False:
                        var text = prop.Value.ValueKind == JsonValueKind.String ? prop.Value.GetString() : prop.Value.ToString();
                        if (!string.IsNullOrWhiteSpace(text) && prop.Name is not ("name" or "docstatus" or "state"))
                            lines.Add(new DetailLine(HumanizeKey(prop.Name), text!));
                        break;
                }
            }
        }
        Walk(details, 0);
        return lines;
    }

    private static string HumanizeKey(string key)
    {
        var sb = new System.Text.StringBuilder();
        foreach (var ch in key)
        {
            if (char.IsUpper(ch) && sb.Length > 0) sb.Append(' ');
            sb.Append(sb.Length == 0 ? char.ToUpperInvariant(ch) : char.ToLowerInvariant(ch));
        }
        return sb.ToString();
    }

    // ---------- Tukar shift ----------
    public async Task<ShiftSwapList> GetShiftSwapsAsync()
    {
        var res = await SendAsync<FrogShiftSwapsResponse>(HttpMethod.Get, "api/ess/v1/shift-swaps");
        return new ShiftSwapList
        {
            Incoming = res.Incoming.Select(x => MapSwap(x, incoming: true)).ToList(),
            Outgoing = res.Outgoing.Select(x => MapSwap(x, incoming: false)).ToList()
        };
    }

    public async Task<ShiftSwap> SubmitShiftSwapAsync(NewShiftSwapRequest request)
    {
        var created = await SendAsync<FrogShiftSwapItem>(
            HttpMethod.Post,
            "api/ess/v1/shift-swaps",
            new
            {
                targetEmployee = request.TargetEmployeeNo.Trim(),
                swapDate = request.SwapDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                targetSwapDate = request.TargetSwapDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                reason = request.Reason,
                submit = true
            });
        return MapSwap(created, incoming: false);
    }

    public async Task AnswerShiftSwapAsync(int id, string answer, string? comment)
    {
        if (!_swapNameById.ContainsKey(id)) await GetShiftSwapsAsync();
        if (!_swapNameById.TryGetValue(id, out var name))
            throw new InvalidOperationException("Permintaan tukar shift tidak ditemukan.");
        await SendAsync(HttpMethod.Post, $"api/ess/v1/shift-swaps/{Uri.EscapeDataString(name)}/{answer}", new { comment });
    }

    private ShiftSwap MapSwap(FrogShiftSwapItem item, bool incoming)
    {
        var id = StableId(item.Name);
        _swapNameById[id] = item.Name;
        _ = DateTime.TryParse(item.SwapDate, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date);
        DateTime? target = DateTime.TryParse(item.TargetSwapDate, CultureInfo.InvariantCulture, DateTimeStyles.None, out var t) ? t : null;
        var state = item.State ?? string.Empty;
        var peerStage = state.Contains("Peer", StringComparison.Ordinal);
        return new ShiftSwap
        {
            Id = id,
            IsIncoming = incoming,
            OtherName = (incoming ? item.RequesterName ?? item.Requester : item.TargetEmployeeName ?? item.TargetEmployee) ?? string.Empty,
            SwapDate = date,
            TargetSwapDate = target,
            RequesterShift = item.RequesterShift,
            TargetShift = item.TargetShift,
            Reason = item.Reason,
            State = state,
            Status = ParseOtherStatus(state),
            AwaitingMyAnswer = incoming && peerStage,
            CanWithdraw = !incoming && peerStage
        };
    }

    // ---------- Jadwal kerja & preferensi shift ----------
    public async Task<IReadOnlyList<ScheduleDay>> GetScheduleAsync(DateTime month)
    {
        var res = await SendAsync<FrogScheduleResponse>(
            HttpMethod.Get, $"api/ess/v1/schedules?month={month:yyyy-MM}");
        return res.Schedules.Select(x =>
        {
            _ = DateTime.TryParse(x.WorkDate, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date);
            return new ScheduleDay
            {
                Date = date,
                Kind = (x.ScheduleType ?? string.Empty).ToUpperInvariant() switch
                {
                    "WORK" => ScheduleKind.Work,
                    "LEAVE" => ScheduleKind.Leave,
                    "HOLIDAY" => ScheduleKind.Holiday,
                    _ => ScheduleKind.Rest
                },
                ShiftType = x.ShiftType,
                Start = ParseWallClock(x.ScheduledStart),
                End = ParseWallClock(x.ScheduledEnd),
                DayCategory = x.DayCategory,
                IsPublicHoliday = x.IsPublicHoliday
            };
        }).OrderBy(d => d.Date).ToList();
    }

    public async Task<IReadOnlyList<ShiftPreference>> GetShiftPreferencesAsync()
    {
        var res = await SendAsync<FrogPreferencesResponse>(HttpMethod.Get, "api/ess/v1/shift-preferences");
        return res.Items.Select(MapPreference).ToList();
    }

    public async Task<ShiftPreference> SubmitShiftPreferenceAsync(NewShiftPreferenceRequest request)
    {
        var created = await SendAsync<FrogPreferenceItem>(
            HttpMethod.Post,
            "api/ess/v1/shift-preferences",
            new
            {
                preferenceType = request.Kind.ToServerValue(),
                fromDate = request.FromDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                toDate = request.ToDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                daysOfWeek = request.Days.Count is 0 or 7
                    ? null
                    : string.Join(",", request.Days.OrderBy(d => ((int)d + 6) % 7).Select(d => d.ToString()[..3])),
                weight = request.Weight,
                reason = request.Reason
            });
        return MapPreference(created);
    }

    private static ShiftPreference MapPreference(FrogPreferenceItem x)
    {
        DateTime? Parse(string? v) => DateTime.TryParse(v, CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : null;
        return new ShiftPreference
        {
            Id = StableId(x.Name),
            Kind = PreferenceDisplay.FromServerValue(x.PreferenceType),
            FromDate = Parse(x.FromDate),
            ToDate = Parse(x.ToDate),
            DaysOfWeek = x.DaysOfWeek,
            Weight = x.Weight,
            Reason = x.Reason,
            IsActive = !string.Equals(x.Status, "Inactive", StringComparison.OrdinalIgnoreCase)
        };
    }

    // ---------- Persetujuan (atasan) ----------
    public async Task<IReadOnlyList<LeaveRequest>> GetApprovalsAsync(bool pendingOnly)
    {
        var res = await SendAsync<FrogApprovalsResponse>(HttpMethod.Get, pendingOnly ? "api/ess/v1/approvals" : "api/ess/v1/approvals/history");
        return res.Items
            .Where(x => string.Equals(x.Doctype, "LeaveApplication", StringComparison.OrdinalIgnoreCase))
            .Select(MapApprovalItemToLeaveRequest)
            .Where(l => pendingOnly || l.Status != LeaveStatus.Pending)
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
    public async Task<IReadOnlyList<ClaimTypeOption>> GetClaimTypesAsync()
    {
        var res = await SendAsync<FrogClaimTypesResponse>(HttpMethod.Get, "api/ess/v1/expense-claims/types");
        return res.Items
            .Where(t => !string.IsNullOrWhiteSpace(t.Name))
            .Select(t => new ClaimTypeOption(ToClaimType(t.Name), t.Name, t.Name))
            .ToList();
    }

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
        var expenseType = !string.IsNullOrWhiteSpace(request.ExpenseType)
            ? request.ExpenseType
            : ResolveExpenseType(
                request.Type,
                (await SendAsync<FrogClaimTypesResponse>(HttpMethod.Get, "api/ess/v1/expense-claims/types")).Items);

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
                     ?? throw new InvalidOperationException("Respons unggah bukti kosong.");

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
        var res = await SendAsync<FrogApprovalsResponse>(HttpMethod.Get, pendingOnly ? "api/ess/v1/approvals" : "api/ess/v1/approvals/history");
        return res.Items
            .Where(x => string.Equals(x.Doctype, "ExpenseClaim", StringComparison.OrdinalIgnoreCase))
            .Select(MapClaimApprovalItem)
            .Where(c => pendingOnly || c.Status != ClaimStatus.Pending)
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
            var rec = MapDayAttendance(day.Date, day.Attendance, day.Punches, day.DayType, day.DayLabel, day.Shift, day.ShiftStart, day.ShiftEnd, includeEmpty: true);
            if (rec is not null)
                list.Add(rec);
        }
        return list;
    }

    private bool? _photoRequired;

    // ---------- Wajah ----------
    public async Task<FaceStatus> GetFaceStatusAsync()
    {
        var res = await SendAsync<FrogFaceStatusResponse>(HttpMethod.Get, "api/ess/v1/face");
        return new FaceStatus
        {
            Required = res.Required,
            MinScore = res.MinScore ?? 0.8m,
            Status = string.IsNullOrWhiteSpace(res.Status) ? "none" : res.Status,
            ActiveRegistration = res.Active?.Name,
            Registrations = (res.Registrations ?? []).Select(MapFaceRegistration).ToList(),
        };
    }

    public async Task<FaceTemplate?> GetFaceTemplateAsync()
    {
        // 404 berarti belum ada registrasi aktif; cek status dulu agar tidak menebak dari pesan error.
        var status = await GetFaceStatusAsync();
        if (status.ActiveRegistration is null) return null;
        var res = await SendAsync<FrogFaceTemplateResponse>(HttpMethod.Get, "api/ess/v1/face/template");
        return res.Template is { Length: > 0 } && !string.IsNullOrEmpty(res.Registration)
            ? new FaceTemplate(res.Registration, res.ModelName, res.ModelVersion, res.Sha256, res.Template)
            : null;
    }

    public async Task RegisterFaceAsync(FaceRegistrationRequest request)
    {
        using var response = await SendRawAsync(
            HttpMethod.Post,
            "api/ess/v1/face/registrations",
            contentFactory: () =>
            {
                var form = new MultipartFormDataContent();
                for (var i = 0; i < request.Photos.Count; i++)
                {
                    var photo = request.Photos[i];
                    var bytes = new ByteArrayContent(photo.Data);
                    bytes.Headers.ContentType = new MediaTypeHeaderValue(photo.ContentType);
                    form.Add(bytes, $"photo_{i + 1}", photo.FileName);
                }
                form.Add(new StringContent(JsonSerializer.Serialize(request.Template)), "template");
                form.Add(new StringContent(request.ModelName), "modelName");
                form.Add(new StringContent(request.ModelVersion), "modelVersion");
                form.Add(new StringContent(request.Consent ? "true" : "false"), "consent");
                if (request.QualityScore is { } q) form.Add(new StringContent(q.ToString(CultureInfo.InvariantCulture)), "qualityScore");
                if (request.LivenessScore is { } l) form.Add(new StringContent(l.ToString(CultureInfo.InvariantCulture)), "livenessScore");
                form.Add(new StringContent(GetOrCreateDeviceId()), "deviceId");
                form.Add(new StringContent(AppInfo.VersionString), "appVersion");
                return form;
            });
    }

    private static FaceRegistrationItem MapFaceRegistration(FrogFaceRegistration r) => new()
    {
        Name = r.Name ?? string.Empty,
        State = r.State,
        ModelVersion = r.ModelVersion,
        Created = r.Created,
    };

    private sealed class FrogFaceStatusResponse
    {
        public bool Required { get; set; }
        public decimal? MinScore { get; set; }
        public string? Status { get; set; }
        public FrogFaceRegistration? Active { get; set; }
        public List<FrogFaceRegistration>? Registrations { get; set; }
    }

    private sealed class FrogFaceRegistration
    {
        public string? Name { get; set; }
        public string? State { get; set; }
        public string? ModelVersion { get; set; }
        public DateTimeOffset? Created { get; set; }
    }

    private sealed class FrogFaceTemplateResponse
    {
        public string? Registration { get; set; }
        public string? ModelName { get; set; }
        public string? ModelVersion { get; set; }
        public string? Sha256 { get; set; }
        public double[]? Template { get; set; }
    }

    public async Task<bool> IsPunchPhotoRequiredAsync()
    {
        if (_photoRequired is { } known) return known;
        var me = await SendAsync<FrogMeResponse>(HttpMethod.Get, "api/ess/v1/me");
        return (_photoRequired = me.Attendance?.RequirePhoto ?? false).Value;
    }

    public Task<AttendanceRecord> ClockInAsync(ClockRequest request) =>
        SubmitPunchAsync("in", request);

    public Task<AttendanceRecord> ClockOutAsync(ClockRequest request) =>
        SubmitPunchAsync("out", request);

    private async Task<AttendanceRecord> SubmitPunchAsync(string type, ClockRequest request)
    {
        var punchId = Guid.NewGuid();
        var payload = new
        {
            id = punchId.ToString(),
            type,
            latitude = request.Latitude,
            longitude = request.Longitude,
            accuracy = request.Accuracy,
            isMockLocation = request.IsMockLocation,
            isDeviceCompromised = request.IsDeviceCompromised,
            isOffline = false,
            deviceTime = request.Timestamp.ToString("yyyy-MM-ddTHH:mm:sszzz", CultureInfo.InvariantCulture),
            deviceId = GetOrCreateDeviceId(),
            deviceInfo = $"{DeviceInfo.Manufacturer} {DeviceInfo.Model} / {DeviceInfo.Platform} {DeviceInfo.VersionString}",
            appVersion = AppInfo.VersionString,
            face = request.Face is { } face
                ? new { score = face.Score, registration = face.Registration, modelVersion = face.ModelVersion, liveness = face.Liveness }
                : null
        };

        using var response = await SendRawAsync(HttpMethod.Post, "api/ess/v1/attendance/punches", payload, allow422Punch: true);
        var punch = await response.Content.ReadFromJsonAsync<FrogPunchResponse>(JsonOptions)
                    ?? throw new InvalidOperationException("Respons punch kosong.");

        if (string.Equals(punch.Status, "rejected", StringComparison.OrdinalIgnoreCase))
        {
            // Lokasi palsu didahulukan, lalu alasan lain; semua ditampilkan agar pengguna tahu apa yang harus dibenahi.
            var messages = punch.Reasons
                .OrderBy(r => string.Equals(r.Code, "mock_location", StringComparison.OrdinalIgnoreCase) ? 0 : 1)
                .Select(r => r.Message)
                .Where(m => !string.IsNullOrWhiteSpace(m))
                .ToList();
            var reason = messages.Count > 0 ? string.Join("\n", messages) : "Absensi ditolak server.";
            throw new InvalidOperationException(reason);
        }

        var warning = request.Photo is { } photo ? await TryUploadPunchPhotoAsync(punchId, photo) : null;

        var record = await GetTodayAttendanceAsync() ?? new AttendanceRecord
        {
            Date = DateTime.Today,
            ClockIn = type == "in" ? DateTime.Now : null,
            ClockOut = type == "out" ? DateTime.Now : null,
            Location = punch.Location?.Name ?? punch.Location?.Code
        };
        record.Warning = warning;
        return record;
    }

    /// <summary>Absen sudah tercatat; kegagalan foto tidak membatalkannya, hanya dilaporkan. Dicoba dua kali.</summary>
    private async Task<string?> TryUploadPunchPhotoAsync(Guid punchId, ReceiptFile photo)
    {
        Exception? last = null;
        for (var attempt = 0; attempt < 2; attempt++)
        {
            try
            {
                using var uploaded = await SendRawAsync(
                    HttpMethod.Post,
                    $"api/ess/v1/attendance/punches/{punchId}/photo",
                    contentFactory: () =>
                    {
                        var bytes = new ByteArrayContent(photo.Data);
                        bytes.Headers.ContentType = new MediaTypeHeaderValue(photo.ContentType);
                        return new MultipartFormDataContent { { bytes, "photo", photo.FileName } };
                    });
                return null;
            }
            catch (Exception ex) when (ex is not UnauthorizedAccessException)
            {
                last = ex;
            }
        }
        return $"Absen tercatat, tetapi foto bukti gagal diunggah ({last?.Message}).";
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
                ServerNetPay = item.NetPay,
                PdfUrl = item.PdfUrl,
                Items = BuildSummaryItems(item)
            };
            _payslipNameById[payslip.Id] = item.Name;

            list.Add(payslip);
        }

        return list;
    }

    /// <summary>Ringkasan untuk daftar: pendapatan kotor dan potongan keseluruhan (selisih kotor dan bersih).</summary>
    private static List<PayslipItem> BuildSummaryItems(FrogPayslipItem item)
    {
        var items = new List<PayslipItem> { new("Pendapatan Kotor", item.GrossEarnings) };
        var totalDeductions = item.GrossEarnings - item.NetPay;
        items.Add(new PayslipItem(item.NetPay > 0 ? "Total Potongan" : "PPh 21", item.NetPay > 0 ? totalDeductions : item.Pph21, isDeduction: true));
        return items;
    }

    public async Task<Payslip> GetPayslipDetailAsync(Payslip payslip)
    {
        if (!_payslipNameById.TryGetValue(payslip.Id, out var name))
            return payslip;

        var res = await SendAsync<FrogPayslipDetail>(HttpMethod.Get, $"api/ess/v1/payslips/{Uri.EscapeDataString(name)}");
        var items = new List<PayslipItem>();
        items.AddRange(res.Earnings.Select(e => new PayslipItem(e.Component ?? "Pendapatan", e.Amount)));
        var deductionLines = res.Deductions.Select(d => new PayslipItem(d.Component ?? "Potongan", d.Amount, isDeduction: true)).ToList();
        items.AddRange(deductionLines);

        // Komponen tidak selalu memuat PPh 21, iuran BPJS karyawan, dan potongan lain. Selisih terhadap gaji bersih
        // resmi ditampilkan sebagai satu baris agar total di layar sama dengan slip.
        var earned = res.Earnings.Sum(e => e.Amount);
        var listed = deductionLines.Sum(d => d.Amount);
        var missing = earned - res.Summary.NetPay - listed;
        if (res.Summary.NetPay > 0 && missing > 0.5m)
        {
            var parts = new List<string>();
            if (res.Pph21 > 0) parts.Add("PPh 21");
            if (res.EmployeeContributions > 0) parts.Add("iuran BPJS");
            items.Add(new PayslipItem(parts.Count > 0 ? $"Potongan lain ({string.Join(", ", parts)})" : "Potongan lain", missing, isDeduction: true));
        }

        return new Payslip
        {
            Id = payslip.Id,
            Period = payslip.Period,
            PayDate = payslip.PayDate,
            ServerNetPay = res.Summary.NetPay > 0 ? res.Summary.NetPay : payslip.ServerNetPay,
            PdfUrl = res.Summary.PdfUrl ?? payslip.PdfUrl,
            Items = items,
            HasFullDetail = true
        };
    }

    public async Task<string> DownloadPayslipPdfAsync(Payslip payslip)
    {
        if (string.IsNullOrWhiteSpace(payslip.PdfUrl))
            throw new InvalidOperationException("PDF slip gaji tidak tersedia.");

        using var response = await SendRawAsync(HttpMethod.Get, payslip.PdfUrl.TrimStart('/'));
        var bytes = await response.Content.ReadAsByteArrayAsync();
        if (bytes.Length < 5 || bytes[0] != '%' || bytes[1] != 'P' || bytes[2] != 'D' || bytes[3] != 'F')
            throw new InvalidOperationException("Server tidak mengembalikan berkas PDF yang valid.");

        var path = Path.Combine(FileSystem.CacheDirectory, $"slip-gaji-{payslip.Period:yyyy-MM}.pdf");
        await File.WriteAllBytesAsync(path, bytes);
        return path;
    }

    public async Task<IReadOnlyList<Announcement>> GetAnnouncementsAsync()
    {
        var res = await SendAsync<FrogAnnouncementsResponse>(HttpMethod.Get, "api/ess/v1/announcements");
        return res.Items.Select(MapAnnouncement).ToList();
    }

    public async Task<Announcement> GetAnnouncementDetailAsync(int id)
    {
        if (!_announcementNameById.ContainsKey(id)) await GetAnnouncementsAsync();
        if (!_announcementNameById.TryGetValue(id, out var name))
            throw new InvalidOperationException("Pengumuman tidak ditemukan.");
        var dto = await SendAsync<FrogAnnouncementItem>(HttpMethod.Get, $"api/ess/v1/announcements/{Uri.EscapeDataString(name)}");
        return MapAnnouncement(dto);
    }

    private Announcement MapAnnouncement(FrogAnnouncementItem a)
    {
        var id = StableId(a.Name);
        _announcementNameById[id] = a.Name;
        _ = DateTime.TryParse(a.PublishFrom, CultureInfo.InvariantCulture, DateTimeStyles.None, out var from);
        DateTime? to = DateTime.TryParse(a.PublishTo, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsedTo)
            ? parsedTo
            : null;

        return new Announcement
        {
            Id = id,
            Name = a.Name,
            Title = a.Title ?? string.Empty,
            Content = a.Body ?? string.Empty,
            Excerpt = a.Excerpt ?? string.Empty,
            PublishedAt = from == default ? DateTime.Today : from,
            PublishTo = to,
            Owner = a.Owner,
            AudienceLabel = a.AudienceLabel,
            RequireAcknowledgment = a.RequireAcknowledgment,
            Acknowledged = a.Acknowledged,
            BannerImageUrl = a.BannerImageUrl ?? a.BannerImage?.Url,
            BannerImage = a.BannerImage is null ? null : MapAnnouncementMedia(a.BannerImage),
            HasAttachment = a.HasAttachment,
            Images = a.Images.Select(MapAnnouncementMedia).ToList(),
            Documents = a.Documents.Select(MapAnnouncementMedia).ToList(),
            Attachments = a.Attachments.Select(MapAnnouncementMedia).ToList()
        };
    }

    private static AnnouncementMedia MapAnnouncementMedia(FrogAnnouncementMediaItem m) => new()
    {
        Id = m.Id ?? string.Empty,
        Source = m.Source ?? string.Empty,
        FileName = m.FileName ?? "Attachment",
        ContentType = m.ContentType ?? string.Empty,
        Size = m.Size,
        Url = m.Url ?? string.Empty,
        DownloadUrl = m.DownloadUrl ?? string.Empty
    };

    public async Task AcknowledgeAnnouncementAsync(int id)
    {
        if (!_announcementNameById.ContainsKey(id)) await GetAnnouncementsAsync();
        if (!_announcementNameById.TryGetValue(id, out var name))
            throw new InvalidOperationException("Pengumuman tidak ditemukan.");
        await SendAsync(HttpMethod.Post, $"api/ess/v1/announcements/{Uri.EscapeDataString(name)}/acknowledge");
    }

    // ---------- Notifikasi & perangkat ----------
    public async Task<IReadOnlyList<AppNotification>> GetNotificationsAsync(bool includeArchived = false)
    {
        var path = includeArchived
            ? "api/ess/v1/notifications?includeArchived=true&take=100"
            : "api/ess/v1/notifications?take=100";
        var res = await SendAsync<FrogNotificationsResponse>(HttpMethod.Get, path);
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

    public async Task ArchiveNotificationAsync(int notificationId)
    {
        if (!_notificationGuidById.TryGetValue(notificationId, out var id))
            return;

        await SendAsync(HttpMethod.Post, $"api/ess/v1/notifications/{id}/archive");
    }

    public async Task UnarchiveNotificationAsync(int notificationId)
    {
        if (!_notificationGuidById.TryGetValue(notificationId, out var id))
            return;

        await SendAsync(HttpMethod.Post, $"api/ess/v1/notifications/{id}/unarchive");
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

    // ---------- Complete document sheet (Inbox / Approvals) ----------
    public Task<DocumentSheet> GetDocumentSheetAsync(string docType, string docName) =>
        SendAsync<DocumentSheet>(
            HttpMethod.Get,
            $"api/ess/v1/documents/{Uri.EscapeDataString(docType)}/{Uri.EscapeDataString(docName)}/sheet");

    public Task<DocumentSheet> RunDocumentActionAsync(string docType, string docName, string action, string? comment) =>
        SendAsync<DocumentSheet>(
            HttpMethod.Post,
            $"api/ess/v1/documents/{Uri.EscapeDataString(docType)}/{Uri.EscapeDataString(docName)}/action",
            new { action, comment });

    public async Task<string> DownloadFileToCacheAsync(string relativeUrl, string fileName)
    {
        if (string.IsNullOrWhiteSpace(relativeUrl))
            throw new InvalidOperationException("Attachment URL is missing.");

        using var response = await SendRawAsync(HttpMethod.Get, relativeUrl.TrimStart('/'));
        var bytes = await response.Content.ReadAsByteArrayAsync();
        var safeName = string.IsNullOrWhiteSpace(fileName) ? "attachment" : Path.GetFileName(fileName);
        if (!Path.HasExtension(safeName))
        {
            var ct = response.Content.Headers.ContentType?.MediaType ?? string.Empty;
            safeName += ct.Contains("pdf", StringComparison.OrdinalIgnoreCase) ? ".pdf"
                : ct.Contains("png", StringComparison.OrdinalIgnoreCase) ? ".png"
                : ct.Contains("jpeg", StringComparison.OrdinalIgnoreCase) || ct.Contains("jpg", StringComparison.OrdinalIgnoreCase) ? ".jpg"
                : "";
        }
        var path = Path.Combine(FileSystem.CacheDirectory, $"ess-{Guid.NewGuid():N}-{safeName}");
        await File.WriteAllBytesAsync(path, bytes);
        return path;
    }

    // ---------- Helper ----------
    private async Task<Employee> FetchProfileWithTokenAsync(string token, string username)
    {
        using var meReq = new HttpRequestMessage(HttpMethod.Get, "api/ess/v1/me");
        meReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var meRes = await _http.SendAsync(meReq);

        if (!meRes.IsSuccessStatusCode)
        {
            var msg = await TryReadErrorAsync(meRes);
            throw new InvalidOperationException(msg ?? $"Gagal memuat profil ({(int)meRes.StatusCode}).");
        }

        var me = await meRes.Content.ReadFromJsonAsync<FrogMeResponse>(JsonOptions)
                 ?? throw new InvalidOperationException("Respons profil kosong.");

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
               ?? throw new InvalidOperationException("Respons server kosong.");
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
            throw new UnauthorizedAccessException("Sesi tidak valid.");
        }

        if (allow422Punch && (int)response.StatusCode == 422)
            return response;

        if (!response.IsSuccessStatusCode)
        {
            var message = await TryReadErrorAsync(response);
            var code = (int)response.StatusCode;
            response.Dispose();
            throw new InvalidOperationException(message ?? $"Server mengembalikan status {code}.");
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
                throw new UnauthorizedAccessException("Sesi tidak valid.");

            using var request = new HttpRequestMessage(HttpMethod.Post, "api/auth/refresh")
            {
                Content = JsonContent.Create(new { refreshToken }, options: JsonOptions)
            };
            using var response = await _http.SendAsync(request);

            if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.BadRequest)
                throw new UnauthorizedAccessException("Sesi berakhir.");

            if (!response.IsSuccessStatusCode)
                throw new InvalidOperationException(
                    await TryReadErrorAsync(response) ?? $"Gagal memperbarui sesi ({(int)response.StatusCode}).");

            var login = await response.Content.ReadFromJsonAsync<FrogLoginResponse>(JsonOptions)
                        ?? throw new InvalidOperationException("Respons refresh kosong.");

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
        JoinDate = DateTime.Today,
        PhotoUrl = me.Image ?? me.PhotoUrl ?? me.PhotoUrlSnakeCase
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
        List<FrogPunchDto>? punches,
        string? dayType = null,
        string? dayLabel = null,
        string? shiftName = null,
        string? shiftStart = null,
        string? shiftEnd = null,
        bool includeEmpty = false)
    {
        var hasPunches = punches is { Count: > 0 };
        if (!includeEmpty && attendance is null && !hasPunches)
            return null;

        var date = DateTime.TryParse(attendance?.Date ?? dateStr, out var d) ? d : DateTime.Today;
        DateTime? checkIn = DateTimeOffset.TryParse(attendance?.CheckIn, out var ci) ? ci.LocalDateTime : null;
        var latestPunchOut = punches?
            .Where(p => string.Equals(p.Type, "out", StringComparison.OrdinalIgnoreCase))
            .Select(p => ParsePunchTime(p.LocalTime, p.PunchTime))
            .Where(time => time.HasValue)
            .OrderByDescending(time => time)
            .FirstOrDefault();
        DateTime? checkOut = latestPunchOut?.LocalDateTime ??
                             (DateTimeOffset.TryParse(attendance?.CheckOut, out var co) ? co.LocalDateTime : null);

        if (checkIn is null && hasPunches)
        {
            var firstIn = punches!.FirstOrDefault(p => string.Equals(p.Type, "in", StringComparison.OrdinalIgnoreCase));
            if (firstIn is not null && DateTimeOffset.TryParse(firstIn.LocalTime ?? firstIn.PunchTime, out var pi))
                checkIn = pi.LocalDateTime;
        }

        return new AttendanceRecord
        {
            Date = date,
            ClockIn = checkIn,
            ClockOut = checkOut,
            IsLate = (attendance?.LateMinutes ?? 0) > 0,
            IsLateOut = (attendance?.EarlyOutMinutes ?? 0) > 0,
            DayType = dayType,
            DayLabel = dayLabel,
            ShiftName = shiftName,
            ShiftStart = shiftStart,
            ShiftEnd = shiftEnd,
            Location = punches?.FirstOrDefault()?.Location,
            Punches = punches?
                .Select(p =>
                {
                    var t = ParsePunchTime(p.LocalTime, p.PunchTime)?.LocalDateTime ?? date;
                    return new AttendancePunchLog
                    {
                        Type = string.IsNullOrWhiteSpace(p.Type) ? "in" : p.Type!,
                        Status = string.IsNullOrWhiteSpace(p.Status) ? "accepted" : p.Status!,
                        Time = t,
                        Location = p.Location,
                        Latitude = p.Latitude.HasValue ? (double)p.Latitude.Value : null,
                        Longitude = p.Longitude.HasValue ? (double)p.Longitude.Value : null,
                        AccuracyMeters = p.AccuracyMeters.HasValue ? (double)p.AccuracyMeters.Value : null,
                        DistanceMeters = p.DistanceMeters.HasValue ? (double)p.DistanceMeters.Value : null,
                        IsOffline = p.IsOffline,
                        HasPhoto = p.HasPhoto,
                        PhotoUrl = p.PhotoUrl
                    };
                })
                .OrderBy(p => p.Time)
                .ToList() ?? []
        };
    }

    private static DateTimeOffset? ParsePunchTime(string? localTime, string? punchTime)
    {
        if (DateTimeOffset.TryParse(localTime, out var local))
            return local;
        return DateTimeOffset.TryParse(punchTime, out var punch) ? punch : null;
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
                throw new InvalidOperationException("Klaim tidak ditemukan.");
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
            ExpenseTypeName = first?.ExpenseType,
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
            Status = ToClaimStatus(item.State, null),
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
            DocType = n.DocType,
            DocName = n.DocName,
            Title = n.Subject,
            Body = n.Body,
            CreatedAt = n.At.LocalDateTime,
            IsRead = n.Read,
            ActionRequired = n.ActionRequired,
            IsArchived = n.Archived,
            SenderName = n.SenderName ?? string.Empty,
            SenderInitials = n.SenderInitials ?? string.Empty,
            SenderPhotoUrl = n.SenderPhotoUrl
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
        public string? Code { get; set; }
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
        public string? Image { get; set; }
        public string? PhotoUrl { get; set; }
        [JsonPropertyName("photo_url")] public string? PhotoUrlSnakeCase { get; set; }
        public FrogMeAttendance? Attendance { get; set; }
    }

    private sealed class FrogMeAttendance
    {
        public bool RequirePhoto { get; set; }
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
        public string? DayType { get; set; }
        public string? DayLabel { get; set; }
        public string? Shift { get; set; }
        public string? ShiftStart { get; set; }
        public string? ShiftEnd { get; set; }
        public FrogAttendanceDto? Attendance { get; set; }
        public List<FrogPunchDto>? Punches { get; set; }
    }

    private sealed class FrogAttendanceDto
    {
        public string? Date { get; set; }
        public string? CheckIn { get; set; }
        public string? CheckOut { get; set; }
        public decimal? LateMinutes { get; set; }
        public decimal? EarlyOutMinutes { get; set; }
    }

    private sealed class FrogPunchDto
    {
        public string? Type { get; set; }
        public string? Status { get; set; }
        public string? PunchTime { get; set; }
        public string? LocalTime { get; set; }
        public string? Location { get; set; }
        public decimal? Latitude { get; set; }
        public decimal? Longitude { get; set; }
        public decimal? AccuracyMeters { get; set; }
        public decimal? DistanceMeters { get; set; }
        public bool IsOffline { get; set; }
        public bool HasPhoto { get; set; }
        public string? PhotoUrl { get; set; }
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

    private sealed class FrogAnnouncementsResponse
    {
        public List<FrogAnnouncementItem> Items { get; set; } = [];
    }

    private sealed class FrogAnnouncementItem
    {
        public string Name { get; set; } = string.Empty;
        public string? Title { get; set; }
        public string? Body { get; set; }
        public string? Excerpt { get; set; }
        public string? PublishFrom { get; set; }
        public string? PublishTo { get; set; }
        public string? Owner { get; set; }
        public string? AudienceLabel { get; set; }
        public bool RequireAcknowledgment { get; set; }
        public bool Acknowledged { get; set; }
        public string? BannerImageUrl { get; set; }
        public FrogAnnouncementMediaItem? BannerImage { get; set; }
        public bool HasAttachment { get; set; }
        public List<FrogAnnouncementMediaItem> Images { get; set; } = [];
        public List<FrogAnnouncementMediaItem> Documents { get; set; } = [];
        public List<FrogAnnouncementMediaItem> Attachments { get; set; } = [];
    }

    private sealed class FrogAnnouncementMediaItem
    {
        public string? Id { get; set; }
        public string? Source { get; set; }
        public string? FileName { get; set; }
        public string? ContentType { get; set; }
        public long Size { get; set; }
        public string? Url { get; set; }
        public string? DownloadUrl { get; set; }
    }

    private sealed class FrogGoalsResponse
    {
        public List<FrogGoalItem> Items { get; set; } = [];
    }

    private sealed class FrogGoalItem
    {
        public string Name { get; set; } = string.Empty;
        public string? Title { get; set; }
        public string? Description { get; set; }
        public string? Period { get; set; }
        public string? Level { get; set; }
        public string? Status { get; set; }
        public decimal ProgressPercent { get; set; }
        public string? EmployeeName { get; set; }
        public string? StartDate { get; set; }
        public string? EndDate { get; set; }
        public FrogGoalParent? Parent { get; set; }
        public List<FrogGoalKeyResult>? KeyResults { get; set; }
    }

    private sealed class FrogGoalParent
    {
        public string? Name { get; set; }
        public string? Title { get; set; }
    }

    private sealed class FrogGoalKeyResult
    {
        public int Index { get; set; }
        public string? Description { get; set; }
        public string? Direction { get; set; }
        public decimal StartValue { get; set; }
        public decimal TargetValue { get; set; }
        public decimal CurrentValue { get; set; }
        public string? Uom { get; set; }
        public bool IsDone { get; set; }
        public decimal Weight { get; set; }
        public decimal ProgressPercent { get; set; }
        public string? Confidence { get; set; }
        public string? LatestUpdate { get; set; }
    }

    private sealed class FrogBiodataResponse
    {
        public List<FrogBiodataCategory> Categories { get; set; } = [];
    }

    private sealed class FrogBiodataCategory
    {
        public string Category { get; set; } = string.Empty;
        public bool AttachmentRequired { get; set; }
        public List<FrogBiodataField> Fields { get; set; } = [];
    }

    private sealed class FrogBiodataField
    {
        public string Field { get; set; } = string.Empty;
        public string? Label { get; set; }
        public string? Type { get; set; }
        public List<string>? Options { get; set; }
        public JsonElement? Value { get; set; }
    }

    private sealed class FrogBiodataRequestsResponse
    {
        public List<FrogBiodataRequestItem> Items { get; set; } = [];
    }

    private sealed class FrogBiodataRequestItem
    {
        public string Name { get; set; } = string.Empty;
        public string? Category { get; set; }
        public string? Reason { get; set; }
        public string? State { get; set; }
        public string? Created { get; set; }
        public List<FrogBiodataChangeItem>? Changes { get; set; }
    }

    private sealed class FrogBiodataChangeItem
    {
        public string? Field { get; set; }
        public string? Label { get; set; }
        public string? CurrentValue { get; set; }
        public string? NewValue { get; set; }
    }

    private sealed class FrogFeedbackRequestsResponse
    {
        public List<FrogFeedbackItem> Items { get; set; } = [];
    }

    private sealed class FrogFeedbackItem
    {
        public string Name { get; set; } = string.Empty;
        public string? Employee { get; set; }
        public string? Relationship { get; set; }
        public string? DueDate { get; set; }
        public bool Submitted { get; set; }
        public string? SubmittedAt { get; set; }
        public string? Instructions { get; set; }
        public string? OverallComment { get; set; }
        public List<FrogFeedbackAnswer>? Answers { get; set; }
    }

    private sealed class FrogFeedbackAnswer
    {
        public int QuestionNo { get; set; }
        public string? Question { get; set; }
        public string? Competency { get; set; }
        public string? AnswerType { get; set; }
        public bool Required { get; set; }
        public int? Score { get; set; }
        public string? Comment { get; set; }
    }

    private sealed class FrogFeedbackResultsResponse
    {
        public List<FrogFeedbackResultItem> Items { get; set; } = [];
    }

    private sealed class FrogFeedbackResultItem
    {
        public string Name { get; set; } = string.Empty;
        public string? Cycle { get; set; }
        public string? ClosedAt { get; set; }
        public int Responses { get; set; }
        public FrogFeedbackOverall? Overall { get; set; }
        public List<FrogFeedbackQuestionResult> Questions { get; set; } = [];
        public string? Notes { get; set; }
        public string? Comments { get; set; }
    }

    private sealed class FrogFeedbackOverall
    {
        public decimal? Self { get; set; }
        public decimal? Manager { get; set; }
        public decimal? Others { get; set; }
    }

    private sealed class FrogFeedbackQuestionResult
    {
        public int QuestionNo { get; set; }
        public string? Question { get; set; }
        public string? Competency { get; set; }
        public decimal? Self { get; set; }
        public decimal? Manager { get; set; }
        public decimal? Peers { get; set; }
        public decimal? DirectReports { get; set; }
        public decimal? InternalCustomers { get; set; }
        public decimal? Others { get; set; }
        public decimal? Gap { get; set; }
    }

    private sealed class FrogShiftSwapsResponse
    {
        public List<FrogShiftSwapItem> Incoming { get; set; } = [];
        public List<FrogShiftSwapItem> Outgoing { get; set; } = [];
    }

    private sealed class FrogShiftSwapItem
    {
        public string Name { get; set; } = string.Empty;
        public string? Requester { get; set; }
        public string? RequesterName { get; set; }
        public string? TargetEmployee { get; set; }
        public string? TargetEmployeeName { get; set; }
        public string? SwapDate { get; set; }
        public string? TargetSwapDate { get; set; }
        public string? RequesterShift { get; set; }
        public string? TargetShift { get; set; }
        public string? Reason { get; set; }
        public string? State { get; set; }
    }

    private sealed class FrogScheduleResponse
    {
        public List<FrogScheduleItem> Schedules { get; set; } = [];
    }

    private sealed class FrogScheduleItem
    {
        public string? WorkDate { get; set; }
        public string? ScheduleType { get; set; }
        public string? DayCategory { get; set; }
        public string? ShiftType { get; set; }
        public string? ScheduledStart { get; set; }
        public string? ScheduledEnd { get; set; }
        public bool IsPublicHoliday { get; set; }
    }

    private sealed class FrogPreferencesResponse
    {
        public List<FrogPreferenceItem> Items { get; set; } = [];
    }

    private sealed class FrogPreferenceItem
    {
        public string Name { get; set; } = string.Empty;
        public string? PreferenceType { get; set; }
        public string? FromDate { get; set; }
        public string? ToDate { get; set; }
        public string? DaysOfWeek { get; set; }
        public int Weight { get; set; }
        public string? Reason { get; set; }
        public string? Status { get; set; }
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
        public decimal NetPay { get; set; }
        public decimal Pph21 { get; set; }
        public string? PdfUrl { get; set; }
    }

    private sealed class FrogPayslipLine
    {
        public string? Component { get; set; }
        public decimal Amount { get; set; }
    }

    private sealed class FrogPayslipDetail
    {
        public FrogPayslipItem Summary { get; set; } = new();
        public List<FrogPayslipLine> Earnings { get; set; } = [];
        public List<FrogPayslipLine> Deductions { get; set; } = [];
        public decimal Pph21 { get; set; }
        public decimal EmployeeContributions { get; set; }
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
        public string? DocType { get; set; }
        public string? DocName { get; set; }
        public DateTimeOffset At { get; set; }
        public bool Read { get; set; }
        public string Type { get; set; } = string.Empty;
        public bool ActionRequired { get; set; }
        public bool Archived { get; set; }
        public DateTimeOffset? ArchivedAt { get; set; }
        public string? SenderName { get; set; }
        public string? SenderInitials { get; set; }
        public string? SenderPhotoUrl { get; set; }
    }

    private sealed class FrogSubordinatesResponse
    {
        public int Total { get; set; }
        public int Skip { get; set; }
        public int Take { get; set; }
        public bool HasMore { get; set; }
        public List<FrogSubordinateItem> Items { get; set; } = [];
    }

    private sealed class FrogSubordinateItem
    {
        public string Employee { get; set; } = string.Empty;
        public string FullName { get; set; } = string.Empty;
        public string? PreferredName { get; set; }
        public string? JobTitle { get; set; }
        public string? Position { get; set; }
        public string? OrganizationUnit { get; set; }
        public string? Company { get; set; }
        public string? Location { get; set; }
        public string Status { get; set; } = "Active";
        public string? WorkEmail { get; set; }
        public string? Mobile { get; set; }
        public string? ReportsTo { get; set; }
        public string? PhotoUrl { get; set; }
    }

    private sealed class FrogWhoIsAwayResponse
    {
        public string Date { get; set; } = string.Empty;
        public string Scope { get; set; } = "today";
        public bool CompanyWide { get; set; }
        public int Total { get; set; }
        public int Skip { get; set; }
        public int Take { get; set; }
        public bool HasMore { get; set; }
        public List<FrogWhoIsAwayItem> Items { get; set; } = [];
    }

    private sealed class FrogWhoIsAwayItem
    {
        public string Employee { get; set; } = string.Empty;
        public string FullName { get; set; } = string.Empty;
        public string? Position { get; set; }
        public string Kind { get; set; } = string.Empty;
        public string? Detail { get; set; }
        public string From { get; set; } = string.Empty;
        public string To { get; set; } = string.Empty;
        public bool HalfDay { get; set; }
        public string? PhotoUrl { get; set; }
    }
}
