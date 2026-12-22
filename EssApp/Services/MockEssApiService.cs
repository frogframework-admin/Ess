using System.Text.Json;
using EssApp.Models;

namespace EssApp.Services;

/// <summary>
/// Backend tiruan di memori (multi-user) untuk demo & pengembangan UI.
/// Akun demo (password semua: "password"):
///   MGR001 – Siti Rahmawati (atasan, bisa menyetujui cuti tim)
///   EMP001 – Budi Santoso, EMP002 – Dewi Lestari, EMP003 – Andi Pratama (anggota tim Siti)
/// </summary>
public class MockEssApiService : IEssApiService
{
    private const string DemoPassword = "password";

    private readonly SessionStore _session;
    private readonly List<Employee> _employees;
    private readonly Dictionary<int, decimal> _basicSalary;
    private readonly Dictionary<LeaveType, int> _entitlements = new()
    {
        [LeaveType.Annual] = 12,
        [LeaveType.Sick] = 12,
        [LeaveType.Special] = 3
    };

    private readonly Dictionary<ClaimType, decimal> _claimLimits = new()
    {
        [ClaimType.Medical] = 10_000_000m,
        [ClaimType.Optical] = 1_500_000m,
        [ClaimType.Training] = 5_000_000m
    };

    private readonly List<LeaveRequest> _leaves = new();
    private readonly List<Claim> _claims = new();
    private readonly Dictionary<int, byte[]> _receipts = new();
    private byte[]? _sampleReceipt;
    private int _nextClaimId = 500;

    private readonly List<(int EmployeeId, AppNotification Notification)> _notifications = new();
    private readonly Dictionary<string, (int EmployeeId, DeviceRegistration Device)> _devices = new();
    private int _nextNotificationId = 900;
    private readonly Dictionary<(int EmployeeId, DateTime Date), AttendanceRecord> _attendance = new();
    private int _nextLeaveId = 100;
    private readonly List<(int EmployeeId, OvertimeRequest Item)> _overtimes = new();
    private readonly List<(int EmployeeId, AttendanceCorrection Item)> _corrections = new();
    private int _nextRequestId = 500;
    private readonly HashSet<(int EmployeeId, int AnnouncementId)> _acknowledged = new();

    private sealed class MockSwap
    {
        public int Id;
        public int RequesterId, TargetId;
        public DateTime SwapDate;
        public DateTime? TargetDate;
        public string Reason = string.Empty;
        public string State = "Pending Peer Approval";
    }
    private readonly List<MockSwap> _swaps = new();

    public MockEssApiService(SessionStore session)
    {
        _session = session;

        _employees = new List<Employee>
        {
            new() { Id = 1, EmployeeNo = "MGR001", FullName = "Siti Rahmawati", Email = "siti.rahmawati@perusahaan.co.id",
                    Phone = "0811-2233-4455", Address = "Jl. Kemang Raya No. 8, Jakarta Selatan",
                    Position = "Engineering Manager", Department = "Teknologi Informasi",
                    ManagerName = "Hendra Wijaya", IsManager = true, JoinDate = new DateTime(2017, 6, 1) },
            new() { Id = 2, EmployeeNo = "EMP001", FullName = "Budi Santoso", Email = "budi.santoso@perusahaan.co.id",
                    Phone = "0812-3456-7890", Address = "Jl. Sudirman No. 45, Jakarta Pusat",
                    Position = "Software Engineer", Department = "Teknologi Informasi",
                    ManagerName = "Siti Rahmawati", ManagerId = 1, JoinDate = new DateTime(2021, 3, 15) },
            new() { Id = 3, EmployeeNo = "EMP002", FullName = "Dewi Lestari", Email = "dewi.lestari@perusahaan.co.id",
                    Phone = "0813-9876-5432", Address = "Jl. Margonda No. 120, Depok",
                    Position = "QA Engineer", Department = "Teknologi Informasi",
                    ManagerName = "Siti Rahmawati", ManagerId = 1, JoinDate = new DateTime(2022, 8, 1) },
            new() { Id = 4, EmployeeNo = "EMP003", FullName = "Andi Pratama", Email = "andi.pratama@perusahaan.co.id",
                    Phone = "0857-1122-3344", Address = "Jl. Pajajaran No. 33, Bogor",
                    Position = "UI/UX Designer", Department = "Teknologi Informasi",
                    ManagerName = "Siti Rahmawati", ManagerId = 1, JoinDate = new DateTime(2023, 1, 9) }
        };

        _basicSalary = new() { [1] = 18_000_000m, [2] = 8_500_000m, [3] = 7_800_000m, [4] = 8_000_000m };

        SeedLeaves();
        SeedOvertimeAndCorrections();
        SeedClaims();
        SeedNotifications();
    }

    /// <summary>Karyawan yang sedang login (diambil dari sesi).</summary>
    private Employee Me
    {
        get
        {
            var id = _session.Employee?.Id ?? throw new UnauthorizedAccessException();
            return _employees.FirstOrDefault(e => e.Id == id) ?? throw new UnauthorizedAccessException();
        }
    }

    private Employee EmployeeOf(int id) => _employees.First(e => e.Id == id);

    private static Task SimulateLatency() => Task.Delay(Random.Shared.Next(250, 600));

    private static T Clone<T>(T source) =>
        JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(source))!;

    // ================= Auth & profil =================
    public async Task<AuthResult> LoginAsync(string username, string password)
    {
        await SimulateLatency();

        var employee = _employees.FirstOrDefault(e =>
            e.EmployeeNo.Equals(username, StringComparison.OrdinalIgnoreCase) ||
            e.Email.Equals(username, StringComparison.OrdinalIgnoreCase));

        if (employee is null || password != DemoPassword)
            throw new UnauthorizedAccessException("NIK atau password salah.");

        return new AuthResult
        {
            Token = $"mock-{Guid.NewGuid():N}",
            ExpiresAt = DateTime.UtcNow.AddHours(8),
            Employee = Clone(employee)
        };
    }

    public async Task<Employee> GetProfileAsync()
    {
        await SimulateLatency();
        return Clone(Me);
    }

    public Task<byte[]?> GetEmployeePhotoAsync(string? photoUrl) => Task.FromResult<byte[]?>(null);

    public async Task<Employee> UpdateProfileAsync(UpdateProfileRequest request)
    {
        await SimulateLatency();
        var me = Me;
        me.Phone = request.Phone;
        me.Address = request.Address;
        return Clone(me);
    }

    // ================= Lembur & koreksi absensi (pribadi) =================
    private void SeedOvertimeAndCorrections()
    {
        var d = DateTime.Today;
        var lastWeek = NextWeekday(d.AddDays(-10));
        _overtimes.Add((2, new OvertimeRequest
        {
            Id = _nextRequestId++, Date = lastWeek, Hours = 2.5m, Reason = "Rilis fitur payroll",
            Status = LeaveStatus.Approved, CreatedAt = lastWeek.AddDays(1), ApproverName = "Siti Rahmawati",
            DecidedAt = lastWeek.AddDays(2)
        }));
        _overtimes.Add((3, new OvertimeRequest
        {
            Id = _nextRequestId++, Date = NextWeekday(d.AddDays(-2)), Hours = 3m, Reason = "Pengujian regresi sebelum rilis",
            Status = LeaveStatus.Pending, CreatedAt = d.AddDays(-1), ApproverName = "Siti Rahmawati"
        }));
        _corrections.Add((2, new AttendanceCorrection
        {
            Id = _nextRequestId++, Date = NextWeekday(d.AddDays(-14)), Type = CorrectionType.MissingOut,
            RecordedCheckIn = NextWeekday(d.AddDays(-14)).AddHours(8), RequestedCheckOut = NextWeekday(d.AddDays(-14)).AddHours(17),
            Reason = "Lupa absen pulang karena rapat di luar kantor", Status = LeaveStatus.Rejected,
            ApproverName = "Siti Rahmawati"
        }));
    }

    public async Task<IReadOnlyList<OvertimeRequest>> GetOvertimeRequestsAsync()
    {
        await SimulateLatency();
        var myId = Me.Id;
        return _overtimes.Where(x => x.EmployeeId == myId).Select(x => x.Item).OrderByDescending(x => x.Date).ToList();
    }

    public async Task<OvertimeRequest> SubmitOvertimeRequestAsync(NewOvertimeRequest request)
    {
        await SimulateLatency();
        var me = Me;
        var date = request.Date.Date;
        if (date > DateTime.Today)
            throw new InvalidOperationException("Lembur tidak bisa diajukan untuk tanggal mendatang.");
        if (request.Hours is < 0.5m or > 12m)
            throw new InvalidOperationException("Durasi lembur harus antara 0,5 dan 12 jam.");
        if (_overtimes.Any(x => x.EmployeeId == me.Id && x.Item.Date == date
                                && x.Item.Status is LeaveStatus.Pending or LeaveStatus.Approved))
            throw new InvalidOperationException("Sudah ada pengajuan lembur pada tanggal tersebut.");

        var item = new OvertimeRequest
        {
            Id = _nextRequestId++, Date = date, Hours = request.Hours, Reason = request.Reason,
            Status = LeaveStatus.Pending, CreatedAt = DateTime.Now, ApproverName = me.ManagerName
        };
        _overtimes.Add((me.Id, item));
        return item;
    }

    public async Task CancelOvertimeRequestAsync(int id)
    {
        await SimulateLatency();
        var item = _overtimes.FirstOrDefault(x => x.EmployeeId == Me.Id && x.Item.Id == id).Item
                   ?? throw new InvalidOperationException("Pengajuan lembur tidak ditemukan.");
        if (item.Status != LeaveStatus.Pending)
            throw new InvalidOperationException("Hanya pengajuan berstatus Menunggu yang bisa dibatalkan.");
        item.Status = LeaveStatus.Cancelled;
        item.DecidedAt = DateTime.Now;
    }

    public async Task<IReadOnlyList<AttendanceCorrection>> GetCorrectionsAsync()
    {
        await SimulateLatency();
        var myId = Me.Id;
        return _corrections.Where(x => x.EmployeeId == myId).Select(x => x.Item).OrderByDescending(x => x.Date).ToList();
    }

    public async Task<AttendanceCorrection> SubmitCorrectionAsync(NewCorrectionRequest request)
    {
        await SimulateLatency();
        var me = Me;
        var date = request.Date.Date;
        if (date > DateTime.Today)
            throw new InvalidOperationException("Koreksi tidak bisa diajukan untuk tanggal mendatang.");
        if (request.Type.NeedsCheckIn() && request.CheckIn is null)
            throw new InvalidOperationException("Isi jam masuk yang benar.");
        if (request.Type.NeedsCheckOut() && request.CheckOut is null)
            throw new InvalidOperationException("Isi jam pulang yang benar.");
        if (request.CheckIn is { } i && request.CheckOut is { } o && request.Type.NeedsCheckIn()
            && request.Type.NeedsCheckOut() && o <= i)
            throw new InvalidOperationException("Jam pulang harus setelah jam masuk.");
        if (_corrections.Any(x => x.EmployeeId == me.Id && x.Item.Date == date && x.Item.Status == LeaveStatus.Pending))
            throw new InvalidOperationException("Masih ada pengajuan koreksi yang berjalan pada tanggal tersebut.");

        var existing = GetOrGenerate(me, date);
        var item = new AttendanceCorrection
        {
            Id = _nextRequestId++, Date = date, Type = request.Type,
            RecordedCheckIn = existing?.ClockIn, RecordedCheckOut = existing?.ClockOut,
            RequestedCheckIn = request.Type.NeedsCheckIn() ? date.Add(request.CheckIn!.Value) : null,
            RequestedCheckOut = request.Type.NeedsCheckOut() ? date.Add(request.CheckOut!.Value) : null,
            Reason = request.Reason, Status = LeaveStatus.Pending, ApproverName = me.ManagerName
        };
        _corrections.Add((me.Id, item));
        return item;
    }

    public async Task CancelCorrectionAsync(int id)
    {
        await SimulateLatency();
        var item = _corrections.FirstOrDefault(x => x.EmployeeId == Me.Id && x.Item.Id == id).Item
                   ?? throw new InvalidOperationException("Pengajuan koreksi tidak ditemukan.");
        if (item.Status != LeaveStatus.Pending)
            throw new InvalidOperationException("Hanya pengajuan berstatus Menunggu yang bisa dibatalkan.");
        item.Status = LeaveStatus.Cancelled;
        item.DecidedAt = DateTime.Now;
    }

    // ================= Persetujuan lain & tukar shift =================
    private IEnumerable<int> TeamIds(int managerId) =>
        _employees.Where(e => e.ManagerId == managerId).Select(e => e.Id);

    private IEnumerable<OtherApproval> TeamOtherApprovals(int managerId)
    {
        var team = TeamIds(managerId).ToHashSet();
        foreach (var (empId, o) in _overtimes.Where(x => team.Contains(x.EmployeeId)))
        {
            var emp = EmployeeOf(empId);
            yield return new OtherApproval
            {
                Id = o.Id, Doctype = "OvertimeRequest", TypeName = "Lembur", EmployeeName = emp.FullName,
                Title = $"Lembur {o.Date:dd MMM yyyy} {o.HoursText}", Reason = o.Reason, Status = o.Status,
                StateText = o.StatusName, CreatedAt = o.CreatedAt,
                Details = new() { new("Tanggal", o.DateText), new("Durasi", o.HoursText), new("Alasan", o.Reason) }
            };
        }
        foreach (var (empId, c) in _corrections.Where(x => team.Contains(x.EmployeeId)))
        {
            var emp = EmployeeOf(empId);
            yield return new OtherApproval
            {
                Id = c.Id, Doctype = "AttendanceCorrection", TypeName = "Koreksi Absensi", EmployeeName = emp.FullName,
                Title = $"{c.TypeName} {c.Date:dd MMM yyyy}", Reason = c.Reason, Status = c.Status,
                StateText = c.StatusName, CreatedAt = c.Date,
                Details = new() { new("Tanggal", c.DateText), new("Jenis", c.TypeName),
                                  new("Tercatat", c.RecordedText.Replace("Tercatat: ", "")),
                                  new("Diajukan", c.RequestedText.Replace("Diajukan: ", "")), new("Alasan", c.Reason) }
            };
        }
    }

    public async Task<IReadOnlyList<OtherApproval>> GetOtherApprovalsAsync(bool pendingOnly)
    {
        await SimulateLatency();
        var me = Me;
        EnsureManager(me);
        var all = TeamOtherApprovals(me.Id);
        return pendingOnly
            ? all.Where(a => a.IsPending).OrderBy(a => a.CreatedAt).ToList()
            : all.Where(a => !a.IsPending).OrderByDescending(a => a.CreatedAt).ToList();
    }

    public async Task<OtherApproval> GetOtherApprovalAsync(int id)
    {
        await SimulateLatency();
        var me = Me;
        EnsureManager(me);
        return TeamOtherApprovals(me.Id).FirstOrDefault(a => a.Id == id)
               ?? throw new InvalidOperationException("Pengajuan tidak ditemukan.");
    }

    public async Task DecideOtherApprovalAsync(int id, bool approve, string? note)
    {
        await SimulateLatency();
        var me = Me;
        EnsureManager(me);
        var team = TeamIds(me.Id).ToHashSet();
        var status = approve ? LeaveStatus.Approved : LeaveStatus.Rejected;

        var overtime = _overtimes.FirstOrDefault(x => team.Contains(x.EmployeeId) && x.Item.Id == id).Item;
        if (overtime is not null)
        {
            if (overtime.Status != LeaveStatus.Pending) throw new InvalidOperationException("Pengajuan sudah diputuskan.");
            overtime.Status = status; overtime.ApproverNote = note; overtime.DecidedAt = DateTime.Now;
            return;
        }
        var correction = _corrections.FirstOrDefault(x => team.Contains(x.EmployeeId) && x.Item.Id == id).Item
                         ?? throw new InvalidOperationException("Pengajuan tidak ditemukan.");
        if (correction.Status != LeaveStatus.Pending) throw new InvalidOperationException("Pengajuan sudah diputuskan.");
        correction.Status = status; correction.DecidedAt = DateTime.Now;
    }

    private ShiftSwap ToSwap(MockSwap w, int myId)
    {
        var incoming = w.TargetId == myId;
        var other = EmployeeOf(incoming ? w.RequesterId : w.TargetId);
        var peer = w.State.Contains("Peer", StringComparison.Ordinal);
        return new ShiftSwap
        {
            Id = w.Id, IsIncoming = incoming, OtherName = other.FullName, SwapDate = w.SwapDate, TargetSwapDate = w.TargetDate,
            RequesterShift = "Pagi", TargetShift = "Siang", Reason = w.Reason, State = w.State,
            Status = w.State.Contains("Reject") ? LeaveStatus.Rejected : w.State.Contains("Cancel") ? LeaveStatus.Cancelled
                   : w.State == "Approved" ? LeaveStatus.Approved : LeaveStatus.Pending,
            AwaitingMyAnswer = incoming && peer, CanWithdraw = !incoming && peer
        };
    }

    public async Task<ShiftSwapList> GetShiftSwapsAsync()
    {
        await SimulateLatency();
        var myId = Me.Id;
        if (_swaps.Count == 0 && myId == 2)
            _swaps.Add(new MockSwap { Id = _nextRequestId++, RequesterId = 3, TargetId = 2, SwapDate = NextWeekday(DateTime.Today.AddDays(3)),
                                      Reason = "Ada keperluan keluarga" });
        return new ShiftSwapList
        {
            Incoming = _swaps.Where(w => w.TargetId == myId).Select(w => ToSwap(w, myId)).ToList(),
            Outgoing = _swaps.Where(w => w.RequesterId == myId).Select(w => ToSwap(w, myId)).ToList()
        };
    }

    public async Task<ShiftSwap> SubmitShiftSwapAsync(NewShiftSwapRequest request)
    {
        await SimulateLatency();
        var me = Me;
        var target = _employees.FirstOrDefault(e => string.Equals(e.EmployeeNo, request.TargetEmployeeNo.Trim(), StringComparison.OrdinalIgnoreCase))
                     ?? throw new InvalidOperationException("Kode karyawan rekan tidak ditemukan.");
        if (target.Id == me.Id) throw new InvalidOperationException("Tidak bisa menukar shift dengan diri sendiri.");
        if (request.SwapDate.Date < DateTime.Today) throw new InvalidOperationException("Tanggal tukar shift tidak boleh di masa lalu.");
        var w = new MockSwap { Id = _nextRequestId++, RequesterId = me.Id, TargetId = target.Id, SwapDate = request.SwapDate.Date,
                               TargetDate = request.TargetSwapDate?.Date, Reason = request.Reason };
        _swaps.Add(w);
        return ToSwap(w, me.Id);
    }

    public async Task AnswerShiftSwapAsync(int id, string answer, string? comment)
    {
        await SimulateLatency();
        var myId = Me.Id;
        var w = _swaps.FirstOrDefault(x => x.Id == id) ?? throw new InvalidOperationException("Permintaan tidak ditemukan.");
        if (!w.State.Contains("Peer")) throw new InvalidOperationException("Permintaan ini sudah diproses.");
        switch (answer)
        {
            case "accept" when w.TargetId == myId: w.State = "Pending Manager Approval"; break;
            case "decline" when w.TargetId == myId:
                if (string.IsNullOrWhiteSpace(comment)) throw new InvalidOperationException("Alasan penolakan wajib diisi.");
                w.State = "Rejected"; break;
            case "withdraw" when w.RequesterId == myId: w.State = "Cancelled"; break;
            default: throw new InvalidOperationException("Aksi tidak diizinkan.");
        }
    }

    // ================= Jadwal kerja & preferensi shift =================
    private readonly List<(int EmployeeId, ShiftPreference Item)> _preferences = new();

    public async Task<IReadOnlyList<ScheduleDay>> GetScheduleAsync(DateTime month)
    {
        await SimulateLatency();
        var first = new DateTime(month.Year, month.Month, 1);
        var days = new List<ScheduleDay>();
        for (var d = first; d.Month == first.Month; d = d.AddDays(1))
        {
            var weekend = d.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;
            var holiday = d.Month == 12 && d.Day == 25;
            var night = !weekend && !holiday && ((d.DayOfYear / 7) % 4 == 3) && d.DayOfWeek is DayOfWeek.Wednesday or DayOfWeek.Thursday;
            days.Add(new ScheduleDay
            {
                Date = d,
                Kind = holiday ? ScheduleKind.Holiday : weekend ? ScheduleKind.Rest : ScheduleKind.Work,
                ShiftType = night ? "Malam" : "Pagi",
                Start = holiday || weekend ? null : night ? d.AddHours(22) : d.AddHours(8),
                End = holiday || weekend ? null : night ? d.AddDays(1).AddHours(6) : d.AddHours(17),
                IsPublicHoliday = holiday
            });
        }
        return days;
    }

    public async Task<IReadOnlyList<ShiftPreference>> GetShiftPreferencesAsync()
    {
        await SimulateLatency();
        var myId = Me.Id;
        return _preferences.Where(x => x.EmployeeId == myId).Select(x => x.Item).OrderByDescending(x => x.FromDate).ToList();
    }

    public async Task<ShiftPreference> SubmitShiftPreferenceAsync(NewShiftPreferenceRequest request)
    {
        await SimulateLatency();
        if (request.ToDate.Date < request.FromDate.Date)
            throw new InvalidOperationException("Tanggal akhir harus sama dengan atau setelah tanggal mulai.");
        var item = new ShiftPreference
        {
            Id = _nextRequestId++, Kind = request.Kind, FromDate = request.FromDate.Date, ToDate = request.ToDate.Date,
            DaysOfWeek = request.Days.Count is 0 or 7 ? null : string.Join(",", request.Days.Select(d => d.ToString()[..3])),
            Weight = request.Weight, Reason = request.Reason
        };
        _preferences.Add((Me.Id, item));
        return item;
    }

    // ================= Cuti (pribadi) =================
    public async Task<IReadOnlyList<LeaveBalance>> GetLeaveBalancesAsync()
    {
        await SimulateLatency();
        return BuildBalances(Me.Id);
    }

    public async Task<IReadOnlyList<LeaveRequest>> GetLeaveRequestsAsync()
    {
        await SimulateLatency();
        var myId = Me.Id;
        return _leaves.Where(l => l.EmployeeId == myId).OrderByDescending(l => l.CreatedAt).ToList();
    }

    public async Task<LeaveRequest> SubmitLeaveRequestAsync(NewLeaveRequest request)
    {
        await SimulateLatency();
        var me = Me;

        var start = request.StartDate.Date;
        var end = request.EndDate.Date;

        if (end < start)
            throw new InvalidOperationException("Tanggal selesai tidak boleh sebelum tanggal mulai.");

        var days = WorkingDays.Count(start, end);
        if (days == 0)
            throw new InvalidOperationException("Rentang tanggal tidak berisi hari kerja.");

        var overlap = _leaves.Any(l => l.EmployeeId == me.Id
                                       && l.Status is LeaveStatus.Pending or LeaveStatus.Approved
                                       && l.StartDate <= end && l.EndDate >= start);
        if (overlap)
            throw new InvalidOperationException("Tanggal bertabrakan dengan pengajuan cuti Anda yang lain.");

        var balance = BuildBalances(me.Id).FirstOrDefault(b => b.Type == request.Type);
        if (balance is not null && days > balance.Remaining)
            throw new InvalidOperationException($"Sisa {balance.TypeName} tidak mencukupi (sisa {balance.Remaining} hari).");

        var leave = NewLeave(me, request.Type, start, end, days, request.Reason, LeaveStatus.Pending, DateTime.Now);
        _leaves.Add(leave);

        if (me.ManagerId is { } managerId)
            Notify(managerId, NotificationTypes.LeaveToApprove, leave.Id,
                   "Pengajuan cuti baru", $"{me.FullName} mengajukan {leave.TypeName} {leave.DateRangeText}.");
        return leave;
    }

    public async Task CancelLeaveRequestAsync(int id)
    {
        await SimulateLatency();
        var leave = _leaves.FirstOrDefault(l => l.Id == id && l.EmployeeId == Me.Id)
                    ?? throw new InvalidOperationException("Pengajuan tidak ditemukan.");
        if (leave.Status != LeaveStatus.Pending)
            throw new InvalidOperationException("Hanya pengajuan berstatus Menunggu yang bisa dibatalkan.");
        leave.Status = LeaveStatus.Cancelled;
        leave.DecidedAt = DateTime.Now;
    }

    // ================= Persetujuan (atasan) =================
    private IEnumerable<LeaveRequest> TeamLeaves(int managerId)
    {
        var teamIds = _employees.Where(e => e.ManagerId == managerId).Select(e => e.Id).ToHashSet();
        return _leaves.Where(l => teamIds.Contains(l.EmployeeId));
    }

    private void EnsureManager(Employee me)
    {
        if (!me.IsManager)
            throw new InvalidOperationException("Menu ini hanya untuk atasan.");
    }

    public async Task<IReadOnlyList<LeaveRequest>> GetApprovalsAsync(bool pendingOnly)
    {
        await SimulateLatency();
        var me = Me;
        EnsureManager(me);

        var team = TeamLeaves(me.Id);
        return pendingOnly
            ? team.Where(l => l.Status == LeaveStatus.Pending).OrderBy(l => l.StartDate).ToList()
            : team.Where(l => l.Status != LeaveStatus.Pending)
                  .OrderByDescending(l => l.DecidedAt ?? l.CreatedAt).ToList();
    }

    public async Task<ApprovalDetail> GetApprovalDetailAsync(int leaveId)
    {
        await SimulateLatency();
        var me = Me;
        EnsureManager(me);

        var leave = TeamLeaves(me.Id).FirstOrDefault(l => l.Id == leaveId)
                    ?? throw new InvalidOperationException("Pengajuan tidak ditemukan atau bukan anggota tim Anda.");

        var conflicts = TeamLeaves(me.Id)
            .Where(l => l.Id != leave.Id
                        && l.EmployeeId != leave.EmployeeId
                        && l.Status is LeaveStatus.Pending or LeaveStatus.Approved
                        && l.StartDate <= leave.EndDate && l.EndDate >= leave.StartDate)
            .OrderBy(l => l.StartDate)
            .ToList();

        return new ApprovalDetail
        {
            Request = leave,
            Balance = BuildBalances(leave.EmployeeId).FirstOrDefault(b => b.Type == leave.Type),
            TeamConflicts = conflicts
        };
    }

    public Task<LeaveRequest> ApproveLeaveAsync(int leaveId, string? note) =>
        DecideAsync(leaveId, approve: true, note);

    public Task<LeaveRequest> RejectLeaveAsync(int leaveId, string note) =>
        DecideAsync(leaveId, approve: false, note);

    private async Task<LeaveRequest> DecideAsync(int leaveId, bool approve, string? note)
    {
        await SimulateLatency();
        var me = Me;
        EnsureManager(me);

        var leave = TeamLeaves(me.Id).FirstOrDefault(l => l.Id == leaveId)
                    ?? throw new InvalidOperationException("Anda tidak berwenang memproses pengajuan ini.");

        if (leave.Status != LeaveStatus.Pending)
            throw new InvalidOperationException($"Pengajuan sudah berstatus {leave.StatusName}.");

        if (!approve && string.IsNullOrWhiteSpace(note))
            throw new InvalidOperationException("Alasan penolakan wajib diisi.");

        leave.Status = approve ? LeaveStatus.Approved : LeaveStatus.Rejected;
        leave.ApproverName = me.FullName;
        leave.ApproverNote = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        leave.DecidedAt = DateTime.Now;

        Notify(leave.EmployeeId, NotificationTypes.LeaveDecided, leave.Id,
               $"Cuti {leave.StatusName.ToLowerInvariant()}",
               $"{leave.TypeName} {leave.DateRangeText} {leave.StatusName.ToLowerInvariant()} oleh {me.FullName}."
               + (leave.HasApproverNote ? $" Catatan: {leave.ApproverNote}" : string.Empty));
        return leave;
    }

    // ================= Klaim reimbursement =================
    private const long MaxReceiptBytes = 5 * 1024 * 1024;

    public Task<IReadOnlyList<ClaimTypeOption>> GetClaimTypesAsync() =>
        Task.FromResult<IReadOnlyList<ClaimTypeOption>>(
            Enum.GetValues<ClaimType>().Select(t => new ClaimTypeOption(t, t.ToDisplayName())).ToList());

    public async Task<IReadOnlyList<ClaimLimit>> GetClaimLimitsAsync()
    {
        await SimulateLatency();
        return BuildClaimLimits(Me.Id);
    }

    public async Task<IReadOnlyList<Claim>> GetClaimsAsync()
    {
        await SimulateLatency();
        var myId = Me.Id;
        RefreshPaidStatus();
        return _claims.Where(c => c.EmployeeId == myId).OrderByDescending(c => c.CreatedAt).ToList();
    }

    public async Task<Claim> GetClaimAsync(int claimId)
    {
        await SimulateLatency();
        RefreshPaidStatus();
        return FindAccessibleClaim(claimId);
    }

    public async Task<byte[]> GetClaimReceiptAsync(int claimId)
    {
        await SimulateLatency();
        var claim = FindAccessibleClaim(claimId);
        if (_receipts.TryGetValue(claim.Id, out var data)) return data;

        // Data seed memakai gambar contoh dari Resources/Raw
        if (_sampleReceipt is null)
        {
            await using var stream = await FileSystem.OpenAppPackageFileAsync("sample_receipt.png");
            using var ms = new MemoryStream();
            await stream.CopyToAsync(ms);
            _sampleReceipt = ms.ToArray();
        }
        return _sampleReceipt;
    }

    public async Task<Claim> SubmitClaimAsync(NewClaimRequest request, ReceiptFile receipt)
    {
        await SimulateLatency();
        var me = Me;

        if (request.Amount <= 0)
            throw new InvalidOperationException("Nominal klaim harus lebih dari 0.");
        if (request.ExpenseDate.Date > DateTime.Today)
            throw new InvalidOperationException("Tanggal transaksi tidak boleh di masa depan.");
        if (request.ExpenseDate.Date < DateTime.Today.AddDays(-90))
            throw new InvalidOperationException("Klaim maksimal 90 hari sejak tanggal transaksi.");
        if (receipt.Data.Length == 0)
            throw new InvalidOperationException("Bukti transaksi wajib dilampirkan.");
        if (receipt.Data.Length > MaxReceiptBytes)
            throw new InvalidOperationException("Ukuran bukti maksimal 5 MB.");

        var limit = BuildClaimLimits(me.Id).FirstOrDefault(l => l.Type == request.Type);
        if (limit is not null && request.Amount > limit.Remaining)
            throw new InvalidOperationException(
                $"Nominal melebihi sisa plafon {limit.TypeName} ({limit.Remaining:C0}).");

        var claim = NewClaim(me, request.Type, request.ExpenseDate.Date, request.Amount, request.Description,
                             ClaimStatus.Pending, DateTime.Now, receipt.FileName, receipt.ContentType);
        _claims.Add(claim);
        _receipts[claim.Id] = receipt.Data;

        if (me.ManagerId is { } managerId)
            Notify(managerId, NotificationTypes.ClaimToApprove, claim.Id,
                   "Klaim baru menunggu", $"{me.FullName} mengajukan klaim {claim.TypeName} sebesar {claim.Amount:C0}.");
        return claim;
    }

    public async Task CancelClaimAsync(int claimId)
    {
        await SimulateLatency();
        var claim = _claims.FirstOrDefault(c => c.Id == claimId && c.EmployeeId == Me.Id)
                    ?? throw new InvalidOperationException("Klaim tidak ditemukan.");
        if (claim.Status != ClaimStatus.Pending)
            throw new InvalidOperationException("Hanya klaim berstatus Menunggu yang bisa dibatalkan.");
        claim.Status = ClaimStatus.Cancelled;
        claim.DecidedAt = DateTime.Now;
    }

    public async Task<IReadOnlyList<Claim>> GetClaimApprovalsAsync(bool pendingOnly)
    {
        await SimulateLatency();
        var me = Me;
        EnsureManager(me);
        RefreshPaidStatus();

        var team = TeamClaims(me.Id);
        return pendingOnly
            ? team.Where(c => c.Status == ClaimStatus.Pending).OrderBy(c => c.CreatedAt).ToList()
            : team.Where(c => c.Status != ClaimStatus.Pending)
                  .OrderByDescending(c => c.DecidedAt ?? c.CreatedAt).ToList();
    }

    public Task<Claim> ApproveClaimAsync(int claimId, string? note) => DecideClaimAsync(claimId, true, note);

    public Task<Claim> RejectClaimAsync(int claimId, string note) => DecideClaimAsync(claimId, false, note);

    private async Task<Claim> DecideClaimAsync(int claimId, bool approve, string? note)
    {
        await SimulateLatency();
        var me = Me;
        EnsureManager(me);

        var claim = TeamClaims(me.Id).FirstOrDefault(c => c.Id == claimId)
                    ?? throw new InvalidOperationException("Anda tidak berwenang memproses klaim ini.");
        if (claim.Status != ClaimStatus.Pending)
            throw new InvalidOperationException($"Klaim sudah berstatus {claim.StatusName}.");
        if (!approve && string.IsNullOrWhiteSpace(note))
            throw new InvalidOperationException("Alasan penolakan wajib diisi.");

        claim.Status = approve ? ClaimStatus.Approved : ClaimStatus.Rejected;
        claim.ApproverName = me.FullName;
        claim.ApproverNote = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        claim.DecidedAt = DateTime.Now;

        Notify(claim.EmployeeId, NotificationTypes.ClaimDecided, claim.Id,
               $"Klaim {claim.StatusName.ToLowerInvariant()}",
               $"Klaim {claim.TypeName} {claim.Amount:C0} {claim.StatusName.ToLowerInvariant()} oleh {me.FullName}."
               + (claim.HasApproverNote ? $" Catatan: {claim.ApproverNote}" : string.Empty));
        return claim;
    }

    private IEnumerable<Claim> TeamClaims(int managerId)
    {
        var teamIds = _employees.Where(e => e.ManagerId == managerId).Select(e => e.Id).ToHashSet();
        return _claims.Where(c => teamIds.Contains(c.EmployeeId));
    }

    /// <summary>Pemilik klaim atau atasannya boleh melihat detail & bukti.</summary>
    private Claim FindAccessibleClaim(int claimId)
    {
        var me = Me;
        var claim = _claims.FirstOrDefault(c => c.Id == claimId)
                    ?? throw new InvalidOperationException("Klaim tidak ditemukan.");
        var isOwner = claim.EmployeeId == me.Id;
        var isManager = EmployeeOf(claim.EmployeeId).ManagerId == me.Id;
        if (!isOwner && !isManager)
            throw new InvalidOperationException("Anda tidak berwenang melihat klaim ini.");
        return claim;
    }

    private List<ClaimLimit> BuildClaimLimits(int employeeId)
    {
        var year = DateTime.Today.Year;
        return _claimLimits.Select(l => new ClaimLimit
        {
            Type = l.Key,
            AnnualLimit = l.Value,
            Used = _claims.Where(c => c.EmployeeId == employeeId && c.Type == l.Key
                                      && c.ExpenseDate.Year == year
                                      && c.Status is ClaimStatus.Pending or ClaimStatus.Approved or ClaimStatus.Paid)
                          .Sum(c => c.Amount)
        }).ToList();
    }

    /// <summary>Klaim disetujui dianggap dibayar pada tanggal gajian (25) setelah disetujui.</summary>
    private void RefreshPaidStatus()
    {
        foreach (var c in _claims.Where(c => c.Status == ClaimStatus.Approved && c.DecidedAt is not null))
        {
            var decided = c.DecidedAt!.Value.Date;
            var payDay = new DateTime(decided.Year, decided.Month, 25);
            if (decided > payDay) payDay = payDay.AddMonths(1);
            if (DateTime.Today >= payDay)
            {
                c.Status = ClaimStatus.Paid;
                c.PaidAt = payDay;
            }
        }
    }

    private Claim NewClaim(Employee emp, ClaimType type, DateTime expenseDate, decimal amount, string description,
                           ClaimStatus status, DateTime createdAt, string fileName = "kuitansi.png",
                           string contentType = "image/png", string? note = null) => new()
    {
        Id = _nextClaimId++,
        EmployeeId = emp.Id,
        EmployeeName = emp.FullName,
        EmployeeNo = emp.EmployeeNo,
        EmployeePosition = emp.Position,
        Type = type,
        ExpenseDate = expenseDate,
        Amount = amount,
        Description = description,
        ReceiptFileName = fileName,
        ReceiptContentType = contentType,
        Status = status,
        CreatedAt = createdAt,
        ApproverName = emp.ManagerName,
        ApproverNote = note,
        DecidedAt = status is ClaimStatus.Approved or ClaimStatus.Rejected or ClaimStatus.Paid
            ? createdAt.AddDays(1) : null
    };

    private void SeedClaims()
    {
        var today = DateTime.Today;
        var budi = EmployeeOf(2);
        var dewi = EmployeeOf(3);
        var andi = EmployeeOf(4);

        // Budi
        _claims.Add(NewClaim(budi, ClaimType.Medical, today.AddDays(-50), 350_000m,
            "Konsultasi dokter umum & obat flu", ClaimStatus.Approved, today.AddDays(-48)));
        _claims.Add(NewClaim(budi, ClaimType.Optical, today.AddDays(-20), 1_200_000m,
            "Lensa kacamata minus baru", ClaimStatus.Approved, today.AddDays(-19)));
        _claims.Add(NewClaim(budi, ClaimType.BusinessTravel, today.AddDays(-3), 185_000m,
            "Taksi ke kantor klien PT Maju Jaya (pulang-pergi)", ClaimStatus.Pending, today.AddDays(-2).AddHours(10)));
        _claims.Add(NewClaim(budi, ClaimType.Other, today.AddDays(-35), 450_000m,
            "Pembelian mouse & keyboard", ClaimStatus.Rejected, today.AddDays(-34),
            note: "Perangkat kerja diajukan lewat tim IT, bukan reimbursement."));

        // Dewi
        _claims.Add(NewClaim(dewi, ClaimType.Training, today.AddDays(-6), 2_500_000m,
            "Ujian sertifikasi ISTQB Foundation", ClaimStatus.Pending, today.AddDays(-5).AddHours(14)));

        // Andi
        _claims.Add(NewClaim(andi, ClaimType.Medical, today.AddDays(-2), 750_000m,
            "Pemeriksaan dokter spesialis kulit", ClaimStatus.Pending, today.AddDays(-1).AddHours(9)));

        RefreshPaidStatus();
    }

    // ================= Absensi =================
    public async Task<AttendanceRecord?> GetTodayAttendanceAsync()
    {
        await SimulateLatency();
        return _attendance.GetValueOrDefault((Me.Id, DateTime.Today));
    }

    public async Task<IReadOnlyList<AttendanceRecord>> GetAttendanceHistoryAsync(int year, int month)
    {
        await SimulateLatency();
        var me = Me;

        var first = new DateTime(year, month, 1);
        var last = first.AddMonths(1).AddDays(-1);
        if (last > DateTime.Today) last = DateTime.Today;

        var list = new List<AttendanceRecord>();
        for (var d = first; d <= last; d = d.AddDays(1))
        {
            var record = d == DateTime.Today
                ? _attendance.GetValueOrDefault((me.Id, d))
                : GetOrGenerate(me, d);
            if (record is not null) list.Add(record);
        }
        return list.OrderByDescending(r => r.Date).ToList();
    }

    public Task<bool> IsPunchPhotoRequiredAsync() => Task.FromResult(false);

    // ---------- Wajah (demo: tidak diwajibkan; registrasi langsung aktif agar alurnya bisa dicoba) ----------
    private FaceTemplate? _faceTemplate;
    private readonly List<FaceRegistrationItem> _faceRegistrations = new();

    public async Task<FaceStatus> GetFaceStatusAsync()
    {
        await SimulateLatency();
        return new FaceStatus
        {
            Required = false,
            Status = _faceTemplate is not null ? "active" : "none",
            ActiveRegistration = _faceTemplate?.Registration,
            Registrations = _faceRegistrations.ToList(),
        };
    }

    public Task<FaceTemplate?> GetFaceTemplateAsync() => Task.FromResult(_faceTemplate);

    public async Task RegisterFaceAsync(FaceRegistrationRequest request)
    {
        if (!request.Consent) throw new InvalidOperationException("The employee's consent is required to register a face.");
        await SimulateLatency();
        var name = $"FACE-DEMO-{_faceRegistrations.Count + 1:000}";
        _faceTemplate = new FaceTemplate(name, request.ModelName, request.ModelVersion, null, request.Template);
        var item = new FaceRegistrationItem { Name = name, State = "Active", ModelVersion = request.ModelVersion, Created = DateTimeOffset.Now };
        _faceRegistrations.Insert(0, item);
    }

    public async Task<AttendanceRecord> ClockInAsync(ClockRequest request)
    {
        if (request.IsMockLocation)
            throw new InvalidOperationException("Lokasi palsu (GPS palsu) terdeteksi. Matikan aplikasi pengubah lokasi lalu coba lagi.");
        await SimulateLatency();
        var key = (Me.Id, DateTime.Today);

        if (_attendance.TryGetValue(key, out var existing) && existing.ClockIn is not null)
            throw new InvalidOperationException("Anda sudah clock-in hari ini.");

        var record = new AttendanceRecord
        {
            Date = DateTime.Today,
            ClockIn = request.Timestamp,
            IsLate = request.Timestamp.TimeOfDay > AppSettings.WorkStartTime,
            Location = FormatLocation(request)
        };
        _attendance[key] = record;
        return record;
    }

    public async Task<AttendanceRecord> ClockOutAsync(ClockRequest request)
    {
        if (request.IsMockLocation)
            throw new InvalidOperationException("Lokasi palsu (GPS palsu) terdeteksi. Matikan aplikasi pengubah lokasi lalu coba lagi.");
        await SimulateLatency();

        if (!_attendance.TryGetValue((Me.Id, DateTime.Today), out var record) || record.ClockIn is null)
            throw new InvalidOperationException("Anda belum clock-in hari ini.");
        if (record.ClockOut is not null)
            throw new InvalidOperationException("Anda sudah clock-out hari ini.");

        record.ClockOut = request.Timestamp;
        return record;
    }

    // ================= Payroll =================
    public async Task<Payslip> GetPayslipDetailAsync(Payslip payslip)
    {
        await SimulateLatency();
        return payslip;
    }

    public Task<string> DownloadPayslipPdfAsync(Payslip payslip) =>
        throw new InvalidOperationException("PDF slip gaji tidak tersedia pada mode demo.");

    public async Task<IReadOnlyList<Payslip>> GetPayslipsAsync(int year)
    {
        await SimulateLatency();
        var me = Me;

        var today = DateTime.Today;
        var lastMonth = year < today.Year ? 12
                      : year == today.Year ? (today.Day >= 25 ? today.Month : today.Month - 1)
                      : 0;
        var joinPeriod = new DateTime(me.JoinDate.Year, me.JoinDate.Month, 1);

        var result = new List<Payslip>();
        for (var m = lastMonth; m >= 1; m--)
        {
            var period = new DateTime(year, m, 1);
            if (period < joinPeriod) break;
            result.Add(BuildPayslip(me, period));
        }
        return result;
    }

    // ================= Pengumuman =================
    public async Task<IReadOnlyList<Announcement>> GetAnnouncementsAsync()
    {
        await SimulateLatency();
        var today = DateTime.Today;
        return new List<Announcement>
        {
            new() { Id = 3, Title = "Jadwal Cuti Bersama Akhir Tahun",
                    Content = "Cuti bersama Natal dan Tahun Baru akan memotong saldo cuti tahunan sebanyak 2 hari. Detail tanggal dapat dilihat di portal HR.",
                    PublishedAt = today.AddDays(-1) },
            new() { Id = 2, Title = "Pembaruan Data BPJS",
                    Content = "Mohon pastikan data keluarga untuk BPJS Kesehatan sudah sesuai. Batas pembaruan data adalah akhir bulan ini.",
                    PublishedAt = today.AddDays(-6) },
            new() { Id = 1, Title = "Town Hall Kuartal IV",
                    Content = "Town hall kuartal IV akan diadakan secara hybrid di Auditorium Lt. 10 dan melalui Teams.",
                    PublishedAt = today.AddDays(-12) }
        }.Select(a =>
        {
            a.Name = $"ANN-{DateTime.Today.Year}-{a.Id:D5}";
            a.Owner = "hr01";
            a.AudienceLabel = "All employees";
            a.RequireAcknowledgment = a.Id == 3;
            a.Acknowledged = _acknowledged.Contains((Me.Id, a.Id));
            return a;
        }).ToList();
    }

    public async Task<Announcement> GetAnnouncementDetailAsync(int id)
    {
        var list = await GetAnnouncementsAsync();
        return list.FirstOrDefault(a => a.Id == id)
            ?? throw new InvalidOperationException("Announcement not found.");
    }

    public async Task AcknowledgeAnnouncementAsync(int id)
    {
        await SimulateLatency();
        _acknowledged.Add((Me.Id, id));
    }

    // ================= Notifikasi & perangkat =================
    public async Task<IReadOnlyList<AppNotification>> GetNotificationsAsync(bool includeArchived = false)
    {
        await SimulateLatency();
        var myId = Me.Id;
        return _notifications.Where(n => n.EmployeeId == myId && (includeArchived || !n.Notification.IsArchived))
                             .Select(n => n.Notification)
                             .OrderByDescending(n => n.CreatedAt)
                             .ToList();
    }

    public async Task<int> GetUnreadNotificationCountAsync()
    {
        await Task.Delay(150);
        var myId = Me.Id;
        return _notifications.Count(n => n.EmployeeId == myId && !n.Notification.IsArchived && !n.Notification.IsRead);
    }

    public async Task MarkNotificationReadAsync(int notificationId)
    {
        await Task.Delay(100);
        var myId = Me.Id;
        var item = _notifications.FirstOrDefault(n => n.EmployeeId == myId && n.Notification.Id == notificationId);
        if (item.Notification is not null) item.Notification.IsRead = true;
    }

    public async Task ArchiveNotificationAsync(int notificationId)
    {
        await Task.Delay(100);
        var myId = Me.Id;
        var item = _notifications.FirstOrDefault(n => n.EmployeeId == myId && n.Notification.Id == notificationId);
        if (item.Notification is not null)
        {
            item.Notification.IsArchived = true;
            item.Notification.IsRead = true;
        }
    }

    public async Task UnarchiveNotificationAsync(int notificationId)
    {
        await Task.Delay(100);
        var myId = Me.Id;
        var item = _notifications.FirstOrDefault(n => n.EmployeeId == myId && n.Notification.Id == notificationId);
        if (item.Notification is not null)
            item.Notification.IsArchived = false;
    }

    public async Task MarkAllNotificationsReadAsync()
    {
        await SimulateLatency();
        var myId = Me.Id;
        foreach (var (_, n) in _notifications.Where(n => n.EmployeeId == myId && !n.Notification.IsArchived)) n.IsRead = true;
    }

    public async Task RegisterDeviceAsync(DeviceRegistration registration)
    {
        await Task.Delay(100);
        _devices[registration.Token] = (Me.Id, registration);
        System.Diagnostics.Debug.WriteLine($"[MockApi] Device terdaftar: {registration.Platform} {registration.Token[..Math.Min(12, registration.Token.Length)]}…");
    }

    public async Task UnregisterDeviceAsync(string token)
    {
        await Task.Delay(100);
        _devices.Remove(token);
    }

    /// <summary>
    /// Simpan notifikasi in-app. Di server sungguhan, di titik inilah push FCM/APNs dikirim
    /// ke semua token milik employeeId.
    /// </summary>
    private void Notify(int employeeId, string type, int refId, string title, string body, DateTime? at = null,
                        bool isRead = false)
    {
        var sender = title.Contains("HR", StringComparison.OrdinalIgnoreCase) ? "HR Department"
            : type is NotificationTypes.LeaveToApprove or NotificationTypes.ClaimToApprove ? "Team Member"
            : "FrogFrame System";
        var parts = sender.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var initials = parts.Length >= 2
            ? string.Concat(parts[0][0], parts[^1][0]).ToUpperInvariant()
            : sender[..Math.Min(2, sender.Length)].ToUpperInvariant();

        _notifications.Add((employeeId, new AppNotification
        {
            Id = _nextNotificationId++,
            Type = type,
            RefId = refId.ToString(),
            Title = title,
            Body = body,
            CreatedAt = at ?? DateTime.Now,
            IsRead = isRead,
            ActionRequired = type is NotificationTypes.LeaveToApprove or NotificationTypes.ClaimToApprove,
            SenderName = sender,
            SenderInitials = initials
        }));
    }

    private void SeedNotifications()
    {
        var now = DateTime.Now;

        foreach (var leave in _leaves.Where(l => l.Status is LeaveStatus.Approved or LeaveStatus.Rejected))
            Notify(leave.EmployeeId, NotificationTypes.LeaveDecided, leave.Id,
                   $"Cuti {leave.StatusName.ToLowerInvariant()}",
                   $"{leave.TypeName} {leave.DateRangeText} {leave.StatusName.ToLowerInvariant()} oleh {leave.ApproverName}.",
                   leave.DecidedAt, isRead: true);

        foreach (var claim in _claims.Where(c => c.Status is ClaimStatus.Paid or ClaimStatus.Rejected))
            Notify(claim.EmployeeId, NotificationTypes.ClaimDecided, claim.Id,
                   claim.Status == ClaimStatus.Paid ? "Klaim dibayarkan" : "Klaim ditolak",
                   claim.Status == ClaimStatus.Paid
                       ? $"Klaim {claim.TypeName} {claim.Amount:C0} sudah dibayarkan bersama gaji."
                       : $"Klaim {claim.TypeName} {claim.Amount:C0} ditolak. Catatan: {claim.ApproverNote}",
                   claim.PaidAt ?? claim.DecidedAt, isRead: claim.Status == ClaimStatus.Rejected);

        foreach (var leave in _leaves.Where(l => l.Status == LeaveStatus.Pending))
        {
            var emp = EmployeeOf(leave.EmployeeId);
            if (emp.ManagerId is { } m)
                Notify(m, NotificationTypes.LeaveToApprove, leave.Id, "Pengajuan cuti baru",
                       $"{emp.FullName} mengajukan {leave.TypeName} {leave.DateRangeText}.", leave.CreatedAt);
        }

        foreach (var claim in _claims.Where(c => c.Status == ClaimStatus.Pending))
        {
            var emp = EmployeeOf(claim.EmployeeId);
            if (emp.ManagerId is { } m)
                Notify(m, NotificationTypes.ClaimToApprove, claim.Id, "Klaim baru menunggu",
                       $"{emp.FullName} mengajukan klaim {claim.TypeName} sebesar {claim.Amount:C0}.", claim.CreatedAt);
        }

        foreach (var emp in _employees)
            Notify(emp.Id, NotificationTypes.Announcement, 3, "Pengumuman baru",
                   "Jadwal Cuti Bersama Akhir Tahun telah diterbitkan.", now.AddDays(-1).AddHours(-2));
    }

    // ================= Data generator =================
    private List<LeaveBalance> BuildBalances(int employeeId)
    {
        var year = DateTime.Today.Year;
        return _entitlements.Select(e => new LeaveBalance
        {
            Type = e.Key,
            Entitlement = e.Value,
            Used = _leaves.Where(l => l.EmployeeId == employeeId
                                      && l.Type == e.Key
                                      && l.StartDate.Year == year
                                      && l.Status is LeaveStatus.Pending or LeaveStatus.Approved)
                          .Sum(l => l.TotalDays)
        }).ToList();
    }

    private LeaveRequest NewLeave(Employee emp, LeaveType type, DateTime start, DateTime end, int days,
                                  string reason, LeaveStatus status, DateTime createdAt,
                                  string? note = null) => new()
    {
        Id = _nextLeaveId++,
        EmployeeId = emp.Id,
        EmployeeName = emp.FullName,
        EmployeeNo = emp.EmployeeNo,
        EmployeePosition = emp.Position,
        Type = type,
        StartDate = start,
        EndDate = end,
        TotalDays = days,
        Reason = reason,
        Status = status,
        CreatedAt = createdAt,
        ApproverName = emp.ManagerName,
        ApproverNote = note,
        DecidedAt = status is LeaveStatus.Approved or LeaveStatus.Rejected ? createdAt.AddDays(1) : null
    };

    private void SeedLeaves()
    {
        var today = DateTime.Today;
        var thisMonth = new DateTime(today.Year, today.Month, 1);
        var siti = EmployeeOf(1);
        var budi = EmployeeOf(2);
        var dewi = EmployeeOf(3);
        var andi = EmployeeOf(4);

        // Budi
        AddSeed(budi, LeaveType.Annual, NextWeekday(thisMonth.AddMonths(-1).AddDays(9)), 3, "Acara keluarga di Yogyakarta", LeaveStatus.Approved);
        AddSeed(budi, LeaveType.Sick, NextWeekday(thisMonth.AddMonths(-2).AddDays(4)), 1, "Demam, surat dokter terlampir", LeaveStatus.Approved);
        AddSeed(budi, LeaveType.Special, NextWeekday(thisMonth.AddMonths(-3).AddDays(14)), 1, "Mengurus dokumen", LeaveStatus.Rejected,
                "Bertepatan dengan closing akhir bulan, mohon ajukan tanggal lain.");
        AddSeed(budi, LeaveType.Annual, NextWeekday(today.AddDays(14)), 2, "Liburan keluarga", LeaveStatus.Pending);

        // Dewi – sengaja bentrok dengan Budi untuk demo "rekan tim yang cuti"
        AddSeed(dewi, LeaveType.Annual, NextWeekday(today.AddDays(15)), 3, "Pulang kampung ke Medan", LeaveStatus.Pending);
        AddSeed(dewi, LeaveType.Annual, NextWeekday(thisMonth.AddMonths(-1).AddDays(2)), 2, "Keperluan pribadi", LeaveStatus.Approved);

        // Andi
        AddSeed(andi, LeaveType.Special, NextWeekday(today.AddDays(7)), 1, "Pernikahan saudara kandung", LeaveStatus.Pending);
        AddSeed(andi, LeaveType.Sick, NextWeekday(thisMonth.AddMonths(-1).AddDays(16)), 2, "Rawat jalan", LeaveStatus.Approved);

        // Siti (atasan juga punya riwayat sendiri)
        AddSeed(siti, LeaveType.Annual, NextWeekday(thisMonth.AddMonths(-2).AddDays(20)), 2, "Liburan", LeaveStatus.Approved);
    }

    private void AddSeed(Employee emp, LeaveType type, DateTime start, int workDays, string reason,
                         LeaveStatus status, string? note = null)
    {
        var end = start;
        var counted = 1;
        while (counted < workDays)
        {
            end = end.AddDays(1);
            if (end.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday)) counted++;
        }

        var createdAt = status == LeaveStatus.Pending
            ? DateTime.Today.AddDays(-Random.Shared.Next(0, 3)).AddHours(9 + Random.Shared.Next(0, 8))
            : start.AddDays(-7).AddHours(10);

        _leaves.Add(NewLeave(emp, type, start, end, workDays, reason, status, createdAt, note));
    }

    private static DateTime NextWeekday(DateTime date)
    {
        while (date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) date = date.AddDays(1);
        return date.Date;
    }

    private AttendanceRecord? GetOrGenerate(Employee emp, DateTime date)
    {
        if (_attendance.TryGetValue((emp.Id, date), out var existing)) return existing;
        if (date >= DateTime.Today || date < emp.JoinDate) return null;
        if (date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) return null;
        if (_leaves.Any(l => l.EmployeeId == emp.Id && l.Status == LeaveStatus.Approved
                             && date >= l.StartDate && date <= l.EndDate)) return null;

        var rnd = new Random(emp.Id * 100_000_000 + date.Year * 10000 + date.Month * 100 + date.Day);
        var clockIn = date.AddHours(7).AddMinutes(40 + rnd.Next(0, 32));
        var clockOut = date.AddHours(17).AddMinutes(rnd.Next(0, 75));

        var record = new AttendanceRecord
        {
            Date = date,
            ClockIn = clockIn,
            ClockOut = clockOut,
            IsLate = clockIn.TimeOfDay > AppSettings.WorkStartTime,
            Location = "Kantor Pusat"
        };
        _attendance[(emp.Id, date)] = record;
        return record;
    }

    private Payslip BuildPayslip(Employee emp, DateTime period)
    {
        var rnd = new Random(emp.Id * 1_000_000 + period.Year * 100 + period.Month);
        var basic = _basicSalary.GetValueOrDefault(emp.Id, 8_000_000m);

        var items = new List<PayslipItem>
        {
            new("Gaji Pokok", basic),
            new("Tunjangan Jabatan", emp.IsManager ? 4_000_000m : 1_500_000m),
            new("Tunjangan Transport", 750_000m),
            new("Tunjangan Makan", 1_100_000m)
        };

        if (!emp.IsManager)
        {
            var overtime = rnd.Next(0, 5) * 250_000m;
            if (overtime > 0) items.Add(new PayslipItem("Lembur", overtime));
        }

        var gross = items.Sum(i => i.Amount);
        var pphRate = gross > 20_000_000m ? 0.10m : 0.05m;
        items.Add(new PayslipItem("BPJS Kesehatan (1%)", Math.Min(basic, 12_000_000m) * 0.01m, true));
        items.Add(new PayslipItem("BPJS TK - JHT (2%)", basic * 0.02m, true));
        items.Add(new PayslipItem("BPJS TK - JP (1%)", Math.Min(basic, 10_547_400m) * 0.01m, true));
        items.Add(new PayslipItem("PPh 21", Math.Round(gross * pphRate / 1000m) * 1000m, true));

        return new Payslip
        {
            Id = emp.Id * 1_000_000 + period.Year * 100 + period.Month,
            Period = period,
            PayDate = new DateTime(period.Year, period.Month, 25),
            Items = items
        };
    }

    // ---------- Sasaran / OKR (demo) ----------
    private readonly List<Goal> _mockGoals =
    [
        new Goal
        {
            Name = "OKR-DEMO-1", Title = "Mempercepat onboarding karyawan baru", Description = "Data demo.",
            Period = "2026-Q4", Level = "Individual", Status = "Active", Progress = 30, IsMine = true,
            StartDate = new DateTime(2026, 10, 1), EndDate = new DateTime(2026, 12, 31), ParentTitle = "Pengalaman karyawan yang lebih baik",
            KeyResults =
            [
                new GoalKeyResult { Index = 0, Description = "Formulir onboarding ditandatangani", Direction = "Increase", StartValue = 0, TargetValue = 100, CurrentValue = 50, Unit = "formulir", Weight = 60, Progress = 50, Confidence = "At risk", LatestUpdate = "Setengah formulir sudah masuk" },
                new GoalKeyResult { Index = 1, Description = "Buku panduan diterbitkan", Direction = "Milestone", Weight = 40, Progress = 0 }
            ]
        }
    ];

    public async Task<IReadOnlyList<Goal>> GetGoalsAsync(GoalScope scope, string? period = null)
    {
        await Task.Delay(150);
        return scope == GoalScope.Mine ? _mockGoals.ToList() : [];
    }

    public async Task<Goal> GetGoalAsync(string name)
    {
        await Task.Delay(100);
        return _mockGoals.First(g => g.Name == name);
    }

    public async Task<Goal> CheckInGoalAsync(string name, int keyResultIndex, GoalCheckIn checkIn)
    {
        await Task.Delay(250);
        var i = _mockGoals.FindIndex(g => g.Name == name);
        var goal = _mockGoals[i];
        var krs = goal.KeyResults.Select(k =>
        {
            if (k.Index != keyResultIndex) return k;
            var current = checkIn.CurrentValue ?? k.CurrentValue;
            var done = checkIn.IsDone ?? k.IsDone;
            var progress = k.IsMilestone
                ? (done ? 100m : 0m)
                : Math.Clamp(k.TargetValue == k.StartValue ? 0 : (current - k.StartValue) / (k.TargetValue - k.StartValue) * 100m, 0m, 100m);
            return new GoalKeyResult
            {
                Index = k.Index, Description = k.Description, Direction = k.Direction, StartValue = k.StartValue, TargetValue = k.TargetValue,
                CurrentValue = current, Unit = k.Unit, IsDone = done, Weight = k.Weight, Progress = progress,
                Confidence = checkIn.Confidence ?? k.Confidence, LatestUpdate = checkIn.LatestUpdate ?? k.LatestUpdate
            };
        }).ToList();
        var total = krs.Sum(k => k.Weight);
        var updated = new Goal
        {
            Name = goal.Name, Title = goal.Title, Description = goal.Description, Period = goal.Period, Level = goal.Level,
            Status = goal.Status, Progress = total <= 0 ? 0 : Math.Round(krs.Sum(k => k.Weight * k.Progress) / total, 1),
            StartDate = goal.StartDate, EndDate = goal.EndDate, ParentTitle = goal.ParentTitle, IsMine = true, KeyResults = krs
        };
        _mockGoals[i] = updated;
        return updated;
    }

    // ---------- Perubahan biodata (demo) ----------
    private readonly List<BiodataChangeRequest> _mockBiodata = [];

    public async Task<IReadOnlyList<BiodataCategory>> GetBiodataAsync()
    {
        await Task.Delay(150);
        return
        [
            new BiodataCategory
            {
                Name = "Contact & address",
                Fields =
                [
                    new BiodataField { Field = "mobile", Label = "Mobile", Type = "Phone", CurrentValue = "081234567890" },
                    new BiodataField { Field = "personal_email", Label = "Personal email", Type = "Email", CurrentValue = "demo@example.com" },
                    new BiodataField { Field = "current_address", Label = "Current address", Type = "Text", CurrentValue = "Jl. Contoh No. 1" },
                    new BiodataField { Field = "emergency_contacts", Label = "Emergency contacts", Type = "Table" }
                ]
            },
            new BiodataCategory
            {
                Name = "Marital status & dependents",
                AttachmentRequired = true,
                Fields =
                [
                    new BiodataField { Field = "marital_status", Label = "Marital status", Type = "Select", Options = ["Single", "Married", "Divorced", "Widowed"], CurrentValue = "Single" },
                    new BiodataField { Field = "ptkp_status", Label = "PTKP status", Type = "Select", Options = ["TK/0", "TK/1", "K/0", "K/1"], CurrentValue = "TK/0" }
                ]
            }
        ];
    }

    public async Task<IReadOnlyList<BiodataChangeRequest>> GetBiodataChangeRequestsAsync()
    {
        await Task.Delay(150);
        return _mockBiodata.OrderByDescending(r => r.CreatedAt).ToList();
    }

    public async Task<BiodataChangeRequest> SubmitBiodataChangeAsync(NewBiodataChangeRequest request)
    {
        await Task.Delay(250);
        var created = new BiodataChangeRequest
        {
            Name = $"BCR-DEMO-{_mockBiodata.Count + 1}",
            Category = request.Category,
            Reason = request.Reason ?? string.Empty,
            Status = LeaveStatus.Pending,
            CreatedAt = DateTime.Now,
            Changes = request.Changes.Select(kv => new BiodataChange { Label = kv.Key, NewValue = kv.Value }).ToList()
        };
        _mockBiodata.Add(created);
        return created;
    }

    public async Task WithdrawBiodataChangeAsync(string name)
    {
        await Task.Delay(150);
        var i = _mockBiodata.FindIndex(r => r.Name == name);
        if (i < 0) return;
        var r = _mockBiodata[i];
        _mockBiodata[i] = new BiodataChangeRequest
        {
            Name = r.Name, Category = r.Category, Reason = r.Reason, Status = LeaveStatus.Cancelled,
            CreatedAt = r.CreatedAt, Changes = r.Changes
        };
    }

    // ---------- Feedback 360 (demo) ----------
    private readonly List<FeedbackForm> _mockFeedback =
    [
        MockFeedback("FBR-DEMO-1", "Rina Ayu", "Rekan", 5),
        MockFeedback("FBR-DEMO-2", "Budi Santoso", "Atasan", 2)
    ];

    private static FeedbackForm MockFeedback(string name, string subject, string relationship, int dueInDays) => new()
    {
        Request = new FeedbackRequest { Name = name, SubjectName = subject, Relationship = relationship, DueDate = DateTime.Today.AddDays(dueInDays) },
        Instructions = "Nilai dengan jujur. Jawaban digabung dengan penilai lain dan tidak ditampilkan dengan nama Anda.",
        Questions =
        [
            new FeedbackQuestion { QuestionNo = 1, Question = "Menjelaskan keputusan dengan jelas", Competency = "Komunikasi", IsRating = true, Required = true },
            new FeedbackQuestion { QuestionNo = 2, Question = "Bekerja sama lintas tim", Competency = "Kolaborasi", IsRating = true, Required = true },
            new FeedbackQuestion { QuestionNo = 3, Question = "Apa yang sebaiknya terus dilakukan?", IsRating = false, Required = false }
        ]
    };

    public async Task<IReadOnlyList<FeedbackRequest>> GetFeedbackRequestsAsync()
    {
        await Task.Delay(150);
        return _mockFeedback.Select(f => f.Request).ToList();
    }

    public async Task<FeedbackForm> GetFeedbackFormAsync(string name)
    {
        await Task.Delay(150);
        return _mockFeedback.First(f => f.Request.Name == name);
    }

    public async Task<FeedbackForm> SaveFeedbackAsync(
        string name, IReadOnlyList<FeedbackAnswerInput> answers, string? overallComment, bool submit)
    {
        await Task.Delay(250);
        var form = _mockFeedback.First(f => f.Request.Name == name);
        foreach (var a in answers)
        {
            var q = form.Questions.FirstOrDefault(x => x.QuestionNo == a.QuestionNo);
            if (q is null) continue;
            q.Score = a.Score;
            q.Comment = a.Comment ?? string.Empty;
        }
        if (submit)
        {
            var missing = form.Questions.Where(q => q.Required && q.IsRating && q.Score is null).ToList();
            if (missing.Count > 0) throw new InvalidOperationException("Pertanyaan wajib belum dijawab.");
            var idx = _mockFeedback.IndexOf(form);
            form = new FeedbackForm
            {
                Request = new FeedbackRequest
                {
                    Name = form.Request.Name, SubjectName = form.Request.SubjectName, Relationship = form.Request.Relationship,
                    DueDate = form.Request.DueDate, Submitted = true, SubmittedAt = DateTime.Now
                },
                Instructions = form.Instructions, OverallComment = overallComment ?? string.Empty, Questions = form.Questions
            };
            _mockFeedback[idx] = form;
        }
        return form;
    }

    public async Task<IReadOnlyList<FeedbackResult>> GetFeedbackResultsAsync()
    {
        await Task.Delay(150);
        return
        [
            new FeedbackResult
            {
                Name = "FB-DEMO", Cycle = "Penilaian 2025", ClosedAt = DateTime.Today.AddDays(-30), Responses = 6,
                OverallSelf = 4.2m, OverallManager = 3.8m, OverallOthers = 3.9m,
                Notes = "Data demo.",
                Questions =
                [
                    new FeedbackQuestionResult { QuestionNo = 1, Question = "Menjelaskan keputusan dengan jelas", Competency = "Komunikasi", Self = 4.5m, Manager = 4m, Peers = 3.8m, Gap = 0.6m }
                ]
            }
        ];
    }

    public async Task<SubordinatesPage> GetSubordinatesAsync(string? search = null, int skip = 0, int take = 10, bool includeInactive = false)
    {
        await Task.Delay(200);
        skip = Math.Max(0, skip);
        take = Math.Clamp(take, 1, 100);

        var all = Enumerable.Range(1, 25).Select(i => new Subordinate
        {
            Employee = $"EMP-{i + 100:D4}",
            FullName = $"Karyawan Bawahan {i:D2}",
            JobTitle = i % 3 == 0 ? "QA Engineer" : i % 2 == 0 ? "Backend Engineer" : "Frontend Engineer",
            OrganizationUnit = i % 2 == 0 ? "DEPT-IT" : "DEPT-OPS",
            Company = "ACME",
            Location = "JKT-HQ",
            Status = i == 25 ? "Left" : "Active",
            WorkEmail = $"bawahan{i:D2}@acme.co.id",
            Mobile = $"+628120000{i:D4}",
            ReportsTo = "EMP-0001"
        }).Where(e => includeInactive || e.Status != "Left");

        var q = search?.Trim();
        if (!string.IsNullOrEmpty(q))
        {
            all = all.Where(e =>
                e.Employee.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                e.FullName.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                (e.JobTitle?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (e.OrganizationUnit?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false));
        }

        var filtered = all.OrderBy(e => e.FullName, StringComparer.OrdinalIgnoreCase).ToList();
        var items = filtered.Skip(skip).Take(take).ToList();
        return new SubordinatesPage(filtered.Count, skip, take, skip + items.Count < filtered.Count, items);
    }

    public async Task<WhoIsAwayPage> GetWhoIsAwayAsync(string scope = "today", string? search = null, int skip = 0, int? take = null)
    {
        await Task.Delay(200);
        skip = Math.Max(0, skip);
        var pageSize = Math.Clamp(take ?? 5, 1, 100);
        var today = DateOnly.FromDateTime(DateTime.Today);
        var normalizedScope = string.Equals(scope?.Trim(), "upcoming", StringComparison.OrdinalIgnoreCase) ? "upcoming" : "today";

        var source = normalizedScope == "upcoming"
            ? Enumerable.Range(1, 7).Select(i => new WhoIsAwayItem
            {
                Employee = $"EMP-{i + 20:D4}",
                FullName = $"Karyawan Cuti Mendatang {i:D2}",
                Position = i % 2 == 0 ? "QA Engineer" : "Product Designer",
                Kind = "Time off",
                Detail = "Annual Leave",
                From = today.AddDays(i).ToString("yyyy-MM-dd"),
                To = today.AddDays(i + 1).ToString("yyyy-MM-dd"),
                HalfDay = false
            })
            : Enumerable.Range(1, 9).Select(i => new WhoIsAwayItem
            {
                Employee = $"EMP-{i + 10:D4}",
                FullName = $"Karyawan Libur {i:D2}",
                Position = i % 2 == 0 ? "Backend Engineer" : "Operations Staff",
                Kind = i <= 4 ? "Time off" : "Day off",
                Detail = i <= 4 ? "Annual Leave" : "Weekly off",
                From = today.ToString("yyyy-MM-dd"),
                To = today.ToString("yyyy-MM-dd"),
                HalfDay = i == 2
            });

        var q = search?.Trim();
        if (!string.IsNullOrEmpty(q))
        {
            source = source.Where(a =>
                a.Employee.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                a.FullName.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                (a.Position?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false) ||
                a.Kind.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                (a.Detail?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false));
        }

        var filtered = source.ToList();
        var items = filtered.Skip(skip).Take(pageSize).ToList();
        return new WhoIsAwayPage(today.ToString("yyyy-MM-dd"), normalizedScope, true, filtered.Count, skip, pageSize, skip + items.Count < filtered.Count, items);
    }

    public async Task<DocumentSheet> GetDocumentSheetAsync(string docType, string docName)
    {
        await SimulateLatency();
        return new DocumentSheet
        {
            DocType = docType,
            DocTypeTitle = docType,
            Name = docName,
            State = "Pending Approval",
            DocStatus = 1,
            Tone = "pending",
            Party = Me.FullName,
            Modified = DateTimeOffset.Now,
            Sections =
            [
                new DocumentSheetSection
                {
                    Title = "Details",
                    Fields =
                    [
                        new DocumentSheetField { Name = "name", Label = "Document", Value = docName },
                        new DocumentSheetField { Name = "employee", Label = "Employee", Value = Me.FullName },
                    ],
                },
            ],
        };
    }

    public Task<DocumentSheet> RunDocumentActionAsync(string docType, string docName, string action, string? comment) =>
        GetDocumentSheetAsync(docType, docName);

    public Task<string> DownloadFileToCacheAsync(string relativeUrl, string fileName) =>
        throw new InvalidOperationException("File preview requires a live server connection.");

    private static string FormatLocation(ClockRequest request) =>
        request.Latitude is { } lat && request.Longitude is { } lon
            ? $"{lat:F5}, {lon:F5}"
            : "Lokasi tidak tersedia";
}
