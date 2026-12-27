using IskurAuto.Core.Entities;
using IskurAuto.Core.Enums;
using IskurAuto.Core.Interfaces;
using IskurAuto.Core.Models;
using IskurAuto.Data.Context;
using IskurAuto.Data.Repositories;
using IskurAuto.Service.Abstractions;
using IskurAuto.Service.Implementations;
using IskurAuto.Service.Interfaces;
using IskurAuto.Service.Security;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace IskurAuto.Tests.Support;

/// <summary>Sabit zaman: testler "bugün" tarihine bağlı kalmaz, sonuçlar her gün aynıdır.</summary>
public sealed class FakeClock : IClock
{
    public FakeClock(DateTime utcNow) => UtcNow = utcNow;
    public DateTime UtcNow { get; set; }
    public DateTime LocalNow => UtcNow.AddHours(3);
    public DateOnly Today => DateOnly.FromDateTime(LocalNow);
    public void AdvanceMinutes(int minutes) => UtcNow = UtcNow.AddMinutes(minutes);
    public void AdvanceSeconds(int seconds) => UtcNow = UtcNow.AddSeconds(seconds);
    public void AdvanceDays(int days) => UtcNow = UtcNow.AddDays(days);
}

/// <summary>"İsteği yapan kullanıcı" taklidi. Testte rol değiştirmek tek satırdır: <c>Current.As(...)</c>.</summary>
public sealed class FakeCurrentUser : ICurrentUser
{
    public bool IsAuthenticated { get; private set; }
    public int UserId { get; private set; }
    public UserRole? Role { get; private set; }
    public int? DepartmentId { get; private set; }
    public string? Email { get; private set; }
    public string? IpAddress => "127.0.0.1";

    public void As(UserRole role, int userId, int? departmentId = null, string? email = null)
    {
        IsAuthenticated = true;
        Role = role;
        UserId = userId;
        DepartmentId = departmentId;
        Email = email ?? $"user{userId}@test.local";
    }

    public void Anonymous()
    {
        IsAuthenticated = false;
        Role = null;
        UserId = 0;
        DepartmentId = null;
        Email = null;
    }
}

/// <summary>Personelin üst çubuktan seçtiği dönem taklidi. Varsayılan: etkin dönem (seçim yok).</summary>
public sealed class FakeTermContext : ITermContext
{
    public int? SelectedTermId { get; set; }
}

public sealed class FakeDocumentStore : IDocumentStore
{
    private readonly Dictionary<string, byte[]> _files = new();

    public async Task<string> SaveAsync(Stream content, string extension, CancellationToken ct = default)
    {
        using var buffer = new MemoryStream();
        await content.CopyToAsync(buffer, ct);
        var name = $"{Guid.NewGuid():N}{extension}";
        _files[name] = buffer.ToArray();
        return name;
    }

    public Task<Stream?> OpenAsync(string storedName, CancellationToken ct = default)
        => Task.FromResult<Stream?>(_files.TryGetValue(storedName, out var bytes) ? new MemoryStream(bytes) : null);
}

public sealed class FakeEmailSender : IEmailSender
{
    public List<(string To, string Subject, string Body)> Sent { get; } = new();

    public Task SendAsync(string to, string subject, string body, CancellationToken ct = default)
    {
        Sent.Add((to, subject, body));
        return Task.CompletedTask;
    }

    /// <summary>Son e-postadaki bağlantıdan jetonu alır.</summary>
    public string LastToken()
    {
        var body = Sent[^1].Body;
        var start = body.IndexOf("token=", StringComparison.Ordinal) + "token=".Length;
        var end = body.IndexOfAny(new[] { '\n', '\r', ' ' }, start);
        return body[start..(end < 0 ? body.Length : end)];
    }
}

public sealed class FakeTokenService : ITokenService
{
    public TokenResult CreateToken(User user, UserRole? actingRole = null) => new($"token-for-{user.Id}", DateTime.UtcNow.AddHours(1));
}

/// <summary>
/// Her test kendi izole, bellek içi SQLite veritabanını kurar.
/// Bağlantı açık kaldığı sürece veritabanı yaşar; test bitince Dispose ile yok olur.
/// </summary>
public sealed class TestDb : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly DbContextOptions<IskurAutoDbContext> _options;

    public FakeClock Clock { get; } = new(new DateTime(2026, 10, 21, 9, 0, 0, DateTimeKind.Utc));
    public FakeCurrentUser Current { get; } = new();
    public FakeTermContext Term { get; } = new();
    public WorkPlanSettings WorkPlanSettings { get; } = new();
    public FakeDocumentStore Documents { get; } = new();

    /// <summary>Testlerin hızlı çalışması için düşük yinelemeli hasher (üretimde 600.000).</summary>
    public IPasswordHasher Hasher { get; } = new Pbkdf2PasswordHasher(iterations: 1_000);

    public TestDb()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();
        _options = new DbContextOptionsBuilder<IskurAutoDbContext>().UseSqlite(_connection, o => o.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery)).Options;

        using var context = new IskurAutoDbContext(_options);
        context.Database.EnsureCreated();
    }

    /// <summary>Dönem süzgeci açık bağlam (uygulamadaki gibi); <see cref="Term"/> ile geçmiş dönem seçilebilir.</summary>
    public IskurAutoDbContext NewContext() => new(_options, Term);

    /// <summary>
    /// Yeni bir "HTTP isteği" gibi davranır: taze DbContext + taze servisler.
    /// Önceki isteğin izlenen nesneleri taşınmadığı için eksik Include gibi hatalar gizlenemez.
    /// </summary>
    public TestScope NewScope() => new(this, NewContext());

    public void Dispose() => _connection.Dispose();
}

/// <summary>Bir "istek" boyunca birlikte yaşayan context, repository'ler ve servisler.</summary>
public sealed class TestScope : IDisposable
{
    public IskurAutoDbContext Context { get; }
    public IAuthService Auth { get; }
    public IPasswordResetService PasswordReset { get; }
    public FakeEmailSender Email { get; } = new();
    public IStudentService Students { get; }
    public IProgramTermService Terms { get; }
    public INotificationService Notifications { get; }
    public IUserService Users { get; }
    public IDepartmentService Departments { get; }
    public IWorkUnitService WorkUnits { get; }
    public IAuditService Audit { get; }
    public IWorkPlanService WorkPlans { get; }
    public ICourseDayService CourseDays { get; }
    public ICalendarService Calendar { get; }
    public ILeaveService Leaves { get; }
    public IAbsenceService Absences { get; }
    public ILeaveSettingsService LeaveSettings { get; }
    public IAttendanceService Attendance { get; }
    public ITaskService Tasks { get; }
    public IAbsenceNoticeService AbsenceNotices { get; }
    public IReportService Reports { get; }
    public ITerminationService Terminations { get; }
    public IAttendanceDisplayService AttendanceDisplay { get; }
    public IWorkRosterService Roster { get; }
    public IAnnouncementService Announcements { get; }
    public IStudentImportService Import { get; }
    public ISignatureSheetService Signatures { get; }

    public TestScope(TestDb db, IskurAutoDbContext context)
    {
        Context = context;

        var users = new UserRepository(context);
        var students = new StudentRepository(context);
        var departments = new DepartmentRepository(context);
        var units = new WorkUnitRepository(context);
        var audit = new AuditService(new AuditLogRepository(context), db.Clock, db.Current);

        Audit = audit;
        var notifier = new NotificationService(new NotificationRepository(context), users, context, db.Clock, db.Current);
        Notifications = notifier;
        Auth = new AuthService(users, context, db.Hasher, new FakeTokenService(), db.Clock, audit, db.Current, students);
        PasswordReset = new PasswordResetService(users, new PasswordResetTokenRepository(context), context, db.Hasher,
            Email, db.Clock, audit, new PasswordResetSettings { FrontendBaseUrl = "http://localhost:5173", TokenMinutes = 30 });
        Terms = new ProgramTermService(new ProgramTermRepository(context), context, db.Clock, audit, db.Current);
        Students = new StudentService(students, users, units, departments, db.Hasher, context, db.Clock, audit, db.Current, new ProgramTermRepository(context), notifier);
        Users = new UserService(users, departments, context, db.Hasher, audit, db.Current);
        Departments = new DepartmentService(departments, context, audit, db.Current);
        WorkUnits = new WorkUnitService(units, context, audit, db.Current);

        var holidays = new HolidayRepository(context);
        var examPeriods = new ExamPeriodRepository(context);
        var courseDays = new StudentCourseDayRepository(context);
        WorkPlans = new WorkPlanService(new WorkPlanRepository(context), students, holidays, examPeriods, courseDays,
            new AttendanceRecordRepository(context), context, db.Clock, audit, db.Current, db.WorkPlanSettings, new LeaveRepository(context), notifier);
        CourseDays = new CourseDayService(students, courseDays, context, audit, db.Current, db.Clock);
        Calendar = new CalendarService(holidays, examPeriods, context, audit, db.Current);

        var leaveRepository = new LeaveRepository(context);
        var absenceRepository = new AbsenceRepository(context);
        var policy = new LeavePolicyService(new SystemSettingRepository(context), context, audit, db.Current);
        LeaveSettings = policy;
        Leaves = new LeaveService(leaveRepository, absenceRepository, students, new WorkPlanRepository(context),
            policy, context, db.Clock, audit, db.Current, notifier);
        Absences = new AbsenceService(absenceRepository, students, context, db.Clock, audit, db.Current);
        Attendance = new AttendanceService(new AttendanceSessionRepository(context), new AttendanceRecordRepository(context),
            students, new WorkPlanRepository(context), leaveRepository, absenceRepository, context, db.Clock, audit, db.Current, db.WorkPlanSettings);
        Tasks = new TaskService(new StudentTaskRepository(context), students, context, db.Clock, audit, db.Current);
        AbsenceNotices = new AbsenceNoticeService(new AbsenceNoticeRepository(context), students, context, db.Clock, audit, db.Current);
        Reports = new ReportService(students, new WorkPlanRepository(context), new AttendanceRecordRepository(context), leaveRepository,
            absenceRepository, new StudentTaskRepository(context), policy, db.WorkPlanSettings, context, db.Clock, audit, db.Current, new ProgramTermRepository(context));
        Terminations = new TerminationService(new TerminationRepository(context), students, Students, leaveRepository, absenceRepository,
            policy, context, db.Clock, audit, db.Current);
        AttendanceDisplay = new AttendanceDisplayService(new SystemSettingRepository(context), new AttendanceSessionRepository(context),
            holidays, context, db.Clock, audit, db.Current);
        Announcements = new AnnouncementService(new AnnouncementRepository(context), new ProgramTermRepository(context), departments, units,
            context, db.Clock, audit, db.Current, notifier);
        Roster = new WorkRosterService(new WorkPlanRepository(context), new AttendanceRecordRepository(context), leaveRepository,
            db.Clock, db.Current);
        Import = new StudentImportService(students, users, departments, new ProgramTermRepository(context), db.Hasher, context, db.Clock, audit, db.Current);
        Signatures = new SignatureSheetService(units, new WorkPlanRepository(context), students, leaveRepository, new AbsenceRepository(context), new AttendanceRecordRepository(context),
            new AttendanceSessionRepository(context), context, db.Clock, audit, db.Current);
    }

    public void Dispose() => Context.Dispose();
}

/// <summary>Testlerin ortak başlangıç verisi (Id'ler kaydedildikten sonra okunabilir).</summary>
public sealed class SeedResult
{
    public int BmId { get; init; }
    public int YmId { get; init; }
    public int AdminId { get; init; }
    public int HeadId { get; init; }          // BM birim sorumlusu
    public int AdvisorId { get; init; }       // BM sorumlu personeli
    public int AdvisorYmId { get; init; }     // YM sorumlu personeli
    public int LabId { get; init; }
    public int LibraryId { get; init; }
    public int MehmetId { get; init; }        // BM öğrencisi, laboratuvar + sorumlu personel atanmış
    public int MehmetUserId { get; init; }
    public int ElifId { get; init; }          // YM öğrencisi, atama yok
    public int ElifUserId { get; init; }
    public int TermId { get; init; }          // etkin program dönemi (2026)
}

public static class TestData
{
    public const string Password = "Demo1234!";

    public static SeedResult Seed(TestDb db)
    {
        using var ctx = db.NewContext();
        var hash = db.Hasher.Hash(Password);
        var start = db.Clock.Today.AddDays(-30);

        var term = new ProgramTerm
        {
            Year = 2026, Name = "2026 İŞKUR Gençlik Programı", IsActive = true,
            StartDate = new DateOnly(2026, 1, 1), EndDate = new DateOnly(2026, 12, 31)
        };
        var bm = new Department { Name = "Bilgisayar Mühendisliği", Code = "BM" };
        var ym = new Department { Name = "Yazılım Mühendisliği", Code = "YM" };
        var lab = new WorkUnit { Name = "Bilgisayar Laboratuvarı" };
        var lib = new WorkUnit { Name = "Kütüphane" };

        var admin = new User { FullName = "Ayşe Kaya", RegistryNumber = "100001", Email = "admin@test.local", PasswordHash = hash, Role = UserRole.FacultyAdmin };
        var head = new User { FullName = "Mehmet Demir", RegistryNumber = "200001", Email = "head@test.local", PasswordHash = hash, Role = UserRole.DepartmentHead, Department = bm };
        var advisor = new User { FullName = "Zeynep Arslan", RegistryNumber = "300001", Email = "advisor@test.local", PasswordHash = hash, Role = UserRole.Advisor, Department = bm };
        var advisorYm = new User { FullName = "Can Er", RegistryNumber = "300002", Email = "advisor.ym@test.local", PasswordHash = hash, Role = UserRole.Advisor, Department = ym };

        var mehmet = NewStudent("Mehmet Öztürk", "mehmet@test.local", "12345678950", "TR400006200000000000000001", "230000001", bm, hash, start, term);
        var elif = NewStudent("Elif Yıldız", "elif@test.local", "23456789138", "TR130006200000000000000002", "240000002", ym, hash, start, term);
        // Ders programı kaydedilmiş öğrenciler (cuma öğleden önce dersli).
        ctx.StudentCourseDays.AddRange(
            new StudentCourseDay { StudentProfile = mehmet, DayOfWeek = DayOfWeek.Friday, Session = CourseSession.Morning },
            new StudentCourseDay { StudentProfile = elif, DayOfWeek = DayOfWeek.Friday, Session = CourseSession.Morning });

        mehmet.UnitAssignments.Add(new StudentUnitAssignment { WorkUnit = lab, StartDate = start, AssignedByUser = admin });
        mehmet.AdvisorAssignments.Add(new AdvisorAssignment { AdvisorUser = advisor, StartDate = start, AssignedByUser = head });

        ctx.AddRange(term, bm, ym, lab, lib, admin, head, advisor, advisorYm, mehmet, elif);
        ctx.SaveChanges();

        return new SeedResult
        {
            BmId = bm.Id, YmId = ym.Id, AdminId = admin.Id, HeadId = head.Id,
            AdvisorId = advisor.Id, AdvisorYmId = advisorYm.Id, LabId = lab.Id, LibraryId = lib.Id,
            MehmetId = mehmet.Id, MehmetUserId = mehmet.UserId, ElifId = elif.Id, ElifUserId = elif.UserId,
            TermId = term.Id
        };
    }

    /// <summary>
    /// Doğrudan veritabanına geçerli izin günleri ekler (rapor, devam ve ilişik kesme testleri için).
    /// Aralıktaki hafta içi günlerden, o ay için plan varsa yalnızca planlı günler; yoksa her hafta içi günü
    /// ayrı bir izin kaydı olur (öğrencinin takvimden seçtiği her gün gibi).
    /// </summary>
    public static int AddLeaveDays(TestDb db, int studentId, DateOnly from, DateOnly to)
    {
        using var ctx = db.NewContext();
        var plans = ctx.WorkPlans.Include(p => p.Days).Where(p => p.StudentProfileId == studentId).ToList();
        var holidays = ctx.Holidays.Where(h => h.Date >= from && h.Date <= to).Select(h => h.Date).ToHashSet();
        var count = 0;
        for (var day = from; day <= to; day = day.AddDays(1))
        {
            if (day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday || holidays.Contains(day)) continue;
            var plan = plans.FirstOrDefault(p => p.Year == day.Year && p.Month == day.Month);
            if (plan is not null && plan.Days.All(d => d.Date != day)) continue;

            ctx.LeaveRequests.Add(new LeaveRequest
            {
                StudentProfileId = studentId, Status = LeaveStatus.Approved, StartDate = day, EndDate = day,
                DaysCounted = 1, AppliedOn = db.Clock.Today
            });
            count++;
        }
        ctx.SaveChanges();
        return count;
    }

    private static StudentProfile NewStudent(string name, string email, string nationalId, string iban,
        string number, Department department, string hash, DateOnly start, ProgramTerm term)
    {
        var profile = new StudentProfile
        {
            ProgramTerm = term,
            User = new User { FullName = name, Email = email, PhoneNumber = "05321234567", PasswordHash = hash, Role = UserRole.Student },
            NationalId = nationalId,
            Iban = iban,
            StudentNumber = number,
            Department = department,
            RegistrationYear = 2023
        };
        profile.Participations.Add(new ProgramParticipation { StartDate = start });
        return profile;
    }
}
