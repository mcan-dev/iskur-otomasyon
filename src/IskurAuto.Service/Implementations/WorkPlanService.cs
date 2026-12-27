using IskurAuto.Core.Constants;
using IskurAuto.Core.Entities;
using IskurAuto.Core.Enums;
using IskurAuto.Core.Exceptions;
using IskurAuto.Core.Interfaces;
using IskurAuto.Core.Models;
using IskurAuto.Service.Abstractions;
using IskurAuto.Service.Common;
using IskurAuto.Service.DTOs;
using IskurAuto.Service.Interfaces;
using IskurAuto.Service.Mapping;
using IskurAuto.Service.WorkPlans;

namespace IskurAuto.Service.Implementations;

public class WorkPlanService : IWorkPlanService
{
    private readonly IWorkPlanRepository _plans;
    private readonly IStudentRepository _students;
    private readonly IHolidayRepository _holidays;
    private readonly IExamPeriodRepository _examPeriods;
    private readonly IStudentCourseDayRepository _courseDays;
    private readonly IAttendanceRecordRepository _attendance;
    private readonly IUnitOfWork _uow;
    private readonly IClock _clock;
    private readonly IAuditService _audit;
    private readonly ICurrentUser _current;
    private readonly WorkPlanSettings _settings;
    private readonly ILeaveRepository _leaves;
    private readonly INotifier _notifier;

    public WorkPlanService(
        IWorkPlanRepository plans, IStudentRepository students, IHolidayRepository holidays,
        IExamPeriodRepository examPeriods, IStudentCourseDayRepository courseDays,
        IAttendanceRecordRepository attendance, IUnitOfWork uow,
        IClock clock, IAuditService audit, ICurrentUser current, WorkPlanSettings settings, ILeaveRepository leaves,
        INotifier notifier)
    {
        _notifier = notifier;
        _leaves = leaves;
        _attendance = attendance;
        _plans = plans;
        _students = students;
        _holidays = holidays;
        _examPeriods = examPeriods;
        _courseDays = courseDays;
        _uow = uow;
        _clock = clock;
        _audit = audit;
        _current = current;
        _settings = settings;
    }

    public async Task<WorkPlanCalendarDto> GetMyCalendarAsync(int year, int month, CancellationToken ct = default)
    {
        _current.RequireRole(UserRole.Student);
        EnsureValidMonth(year, month);

        var student = await LoadMineAsync(ct);
        return await BuildCalendarAsync(student, year, month, ct);
    }

    public async Task<WorkPlanDto> GetMyPlanAsync(int year, int month, CancellationToken ct = default)
    {
        _current.RequireRole(UserRole.Student);
        EnsureValidMonth(year, month);

        var student = await LoadMineAsync(ct);
        var plan = await _plans.GetWithDaysAsync(student.Id, year, month, ct)
            ?? throw new NotFoundException("Bu ay için kayıtlı bir planınız yok.");

        return plan.ToDto(_settings);
    }

    public async Task<IReadOnlyList<WorkPlanDto>> ListMyPlansAsync(CancellationToken ct = default)
    {
        _current.RequireRole(UserRole.Student);

        var student = await LoadMineAsync(ct);
        var plans = await _plans.ListByStudentAsync(student.Id, ct);
        return plans.Select(p => p.ToDto(_settings)).ToList();
    }

    public async Task<WorkPlanDto> SaveMyPlanAsync(SaveWorkPlanRequest request, CancellationToken ct = default)
    {
        _current.RequireRole(UserRole.Student);
        EnsureValidMonth(request.Year, request.Month);

        var student = await LoadMineAsync(ct);
        CourseDayService.EnsureIbanSaved(student);
        if (!student.IsActive)
            throw new ConflictException("Programda aktif olmadığınız için plan oluşturamazsınız.");

        var existing = await _plans.GetWithDaysAsync(student.Id, request.Year, request.Month, ct);
        EnsureStudentMayEdit(existing, request.Year, request.Month, request.Submit);
        if (!CourseDayService.IsSaved(await _courseDays.GetByStudentAsync(student.Id, ct)))
            throw new DomainValidationException("CourseDays", "Önce ders programınızı kaydedin. Çalışma günleri ders programınıza göre seçilir.");

        return await SaveAsync(student, existing, request, ct);
    }

    public async Task<IReadOnlyList<WorkPlanDto>> SearchAsync(WorkPlanSearchQuery query, CancellationToken ct = default)
    {
        _current.RequireRole(UserRole.FacultyAdmin, UserRole.DepartmentHead, UserRole.Advisor);
        EnsureValidMonth(query.Year, query.Month);

        var criteria = new WorkPlanSearchCriteria
        {
            Year = query.Year,
            Month = query.Month,
            StudentId = query.StudentId,
            DepartmentId = query.DepartmentId,
            AdvisorUserId = query.AdvisorUserId,
            Status = query.Status
        };

        switch (_current.Role)
        {
            case UserRole.DepartmentHead:
                criteria.DepartmentId = _current.DepartmentId
                    ?? throw new ForbiddenException("Hesabınıza bir bölüm atanmamış.");
                break;
            case UserRole.Advisor:
                criteria.AdvisorUserId = _current.UserId;
                break;
        }

        var plans = await _plans.SearchAsync(criteria, ct);
        return plans.Select(p => p.ToDto(_settings)).ToList();
    }

    public async Task<WorkPlanDto> GetByIdAsync(int planId, CancellationToken ct = default)
    {
        _current.RequireRole(UserRole.FacultyAdmin, UserRole.DepartmentHead, UserRole.Advisor, UserRole.Student);

        var plan = await _plans.GetDetailAsync(planId, ct)
            ?? throw new NotFoundException("Plan bulunamadı.");
        EnsureCanView(plan.StudentProfile);

        return plan.ToDto(_settings);
    }

    public async Task<WorkPlanCalendarDto> GetStudentCalendarAsync(int studentId, int year, int month, CancellationToken ct = default)
    {
        _current.RequireRole(UserRole.FacultyAdmin, UserRole.DepartmentHead, UserRole.Advisor);
        EnsureValidMonth(year, month);

        var student = await LoadAsync(studentId, ct);
        return await BuildCalendarAsync(student, year, month, ct);
    }

    /// <summary>
    /// Fakülte sekreterinin notlu plan düzeltmesi (ya da öğrenci adına plan girişi). Gönderilmiş bir plan
    /// düzeltiliyorsa not zorunludur; plandan çıkarılan günlerdeki izinler iptal edilir ve hak iade edilir.
    /// Devam kaydı olan gün plandan çıkarılamaz.
    /// </summary>
    public async Task<WorkPlanDto> SaveForStudentAsync(int studentId, SaveWorkPlanRequest request, CancellationToken ct = default)
    {
        _current.RequireRole(UserRole.FacultyAdmin);
        EnsureValidMonth(request.Year, request.Month);
        EnsureNotPastMonth(request.Year, request.Month);

        var student = await LoadAsync(studentId, ct);
        var existing = await _plans.GetWithDaysAsync(student.Id, request.Year, request.Month, ct);
        var note = request.CorrectionNote?.Trim();

        // Geçmişe yönelik düzeltme yapılamaz: içinde bulunulan ayda da bugünden önceki günler olduğu gibi kalır.
        if (existing is not null && existing.Status.IsEffective())
        {
            var today = _clock.Today;
            var before = existing.Days.Select(d => d.Date).Where(d => d < today).ToHashSet();
            var after = request.Days.Select(d => d.Date).Where(d => d < today).ToHashSet();
            if (!before.SetEquals(after))
                throw new ConflictException("Geçmiş günler düzeltilemez; yalnızca bugün ve sonrasındaki günleri değiştirebilirsiniz.");
        }
        if (existing is not null && existing.Status.IsEffective() && string.IsNullOrEmpty(note))
            throw new DomainValidationException(nameof(request.CorrectionNote), "Gönderilmiş planı düzeltirken öğrenciye görünecek bir not yazmalısınız.");

        var month = await LoadMonthAsync(student, request.Year, request.Month, ct);
        var days = request.Days.Select(d => new PlannedDay(d.Date, d.Note?.Trim())).ToList();
        var errors = WorkPlanRules.Validate(month, days, _settings);
        if (errors.Count > 0)
            throw new DomainValidationException(new Dictionary<string, string[]> { ["Days"] = errors.ToArray() });
        await EnsureLifetimeLimitAsync(student, request.Year, request.Month, days, ct);

        var keep = days.Select(d => d.Date).ToHashSet();
        var removed = existing?.Days.Select(d => d.Date).Where(d => !keep.Contains(d)).ToHashSet() ?? new HashSet<DateOnly>();
        if (removed.Count > 0)
        {
            var worked = (await _attendance.SearchAsync(new AttendanceSearchCriteria { StudentId = student.Id, Year = request.Year, Month = request.Month }, ct))
                .Select(r => r.Date).Where(removed.Contains).Distinct().OrderBy(d => d).ToList();
            if (worked.Count > 0)
                throw new ConflictException($"Devam kaydı olan gün plandan çıkarılamaz: {string.Join(", ", worked.Select(d => d.ToString("dd.MM.yyyy")))}.");
        }

        var plan = existing;
        if (plan is null)
        {
            plan = new MonthlyWorkPlan { StudentProfileId = student.Id, Year = request.Year, Month = request.Month };
            await _plans.AddAsync(plan);
        }

        // Sekreterin girdiği ya da düzelttiği plan geçerli (gönderilmiş) plandır.
        if (!plan.Status.IsEffective() || plan.Status == WorkPlanStatus.RevisionRequested)
            plan.Status = WorkPlanStatus.Submitted;
        plan.SubmittedAt ??= _clock.UtcNow;
        plan.LastSavedAt = _clock.UtcNow;
        if (!string.IsNullOrEmpty(note))
        {
            plan.ReviewedByUserId = _current.UserId;
            plan.ReviewedAt = _clock.UtcNow;
            plan.ReviewNote = note;
        }
        ApplyDays(plan, days, month);

        var refunded = await CancelLeavesOnAsync(student.Id, request.Year, request.Month, removed, "Gün plandan çıkarıldı; izin hakkı iade edildi.", ct);
        AddRevision(plan, existing is null ? WorkPlanAction.Submitted : WorkPlanAction.Corrected, note, days.Select(d => d.Date));
        await _notifier.NotifyAsync(student.UserId, NotificationType.PlanCorrected, "Çalışma planınız düzeltildi",
            $"{TurkishText.MonthYear(request.Year, request.Month)} planınız fakülte sekreteri tarafından {(existing is null ? "girildi" : "düzeltildi")}." +
            (string.IsNullOrEmpty(note) ? "" : $" Not: {note}") + (refunded > 0 ? $" Plandan çıkarılan {refunded} günün izni iade edildi." : ""), "/plan");

        await using var tx = await _uow.BeginTransactionAsync(ct);
        await _uow.SaveChangesAsync(ct);
        await _audit.RecordAsync(existing is null ? AuditActions.WorkPlanSaved : AuditActions.WorkPlanCorrected, nameof(MonthlyWorkPlan), plan.Id,
            $"{TurkishText.MonthYear(request.Year, request.Month)} planı sekreter tarafından {(existing is null ? "girildi" : "düzeltildi")}, {days.Count} gün" +
            (refunded > 0 ? $"; {refunded} günlük izin iade edildi" : ""), ct: ct);
        await _uow.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return (await _plans.GetDetailAsync(plan.Id, ct))!.ToDto(_settings);
    }

    public async Task<WorkLifetimeDto> GetMyLifetimeAsync(CancellationToken ct = default)
    {
        _current.RequireRole(UserRole.Student);
        var student = await LoadMineAsync(ct);
        return await LifetimeAsync(student, ct);
    }

    public async Task<WorkLifetimeDto> GetStudentLifetimeAsync(int studentId, CancellationToken ct = default)
    {
        _current.RequireRole(UserRole.FacultyAdmin, UserRole.DepartmentHead, UserRole.Advisor);
        var student = await LoadAsync(studentId, ct);
        return await LifetimeAsync(student, ct);
    }

    /// <summary>
    /// Sekreter gönderilmiş planı notla öğrenciye geri çevirir. Ay henüz başlamadıysa plan reddedilir: yeniden
    /// gönderilene kadar geçerli değildir, planın günlerindeki izinler iade edilir. Ay başladıysa yalnızca düzenleme
    /// istenir ve yeniden gönderilene kadar mevcut plan geçerli kalır. Geri çevrilmeyen plan kendiliğinden geçerlidir.
    /// </summary>
    public async Task<WorkPlanDto> RequestRevisionAsync(int planId, RequestRevisionRequest request, CancellationToken ct = default)
    {
        _current.RequireRole(UserRole.FacultyAdmin);

        var plan = await _plans.GetDetailAsync(planId, ct)
            ?? throw new NotFoundException("Plan bulunamadı.");
        EnsureNotPastMonth(plan.Year, plan.Month);
        var note = request.Note?.Trim();
        if (string.IsNullOrEmpty(note))
            throw new DomainValidationException(nameof(request.Note), "Öğrenciye ne düzenlemesi gerektiğini not olarak yazmalısınız.");
        if (plan.Status == WorkPlanStatus.Draft)
            throw new ConflictException("Taslak plan henüz gönderilmedi; geri çevrilemez.");
        if (plan.Status == WorkPlanStatus.Rejected)
            throw new ConflictException("Bu plan zaten reddedildi; öğrencinin yeniden göndermesi bekleniyor.");
        if (plan.Status == WorkPlanStatus.RevisionRequested)
            throw new ConflictException("Bu plan için zaten düzenleme istendi.");

        var reject = new DateOnly(plan.Year, plan.Month, 1) > _clock.Today;
        var name = TurkishText.MonthYear(plan.Year, plan.Month);
        var refunded = 0;
        if (reject)
        {
            var planned = plan.Days.Select(d => d.Date).ToHashSet();
            refunded = await CancelLeavesOnAsync(plan.StudentProfileId, plan.Year, plan.Month, planned, "Plan reddedildi; izin hakkı iade edildi.", ct);
        }

        plan.Status = reject ? WorkPlanStatus.Rejected : WorkPlanStatus.RevisionRequested;
        plan.ReviewedByUserId = _current.UserId;
        plan.ReviewedAt = _clock.UtcNow;
        plan.ReviewNote = note;
        AddRevision(plan, reject ? WorkPlanAction.Rejected : WorkPlanAction.RevisionRequested, note, plan.Days.Select(d => d.Date));
        await _notifier.NotifyAsync(plan.StudentProfile.UserId, NotificationType.PlanRevisionRequested,
            reject ? "Planınız reddedildi" : "Planınız için düzenleme istendi",
            (reject
                ? $"{name} planınızı {DeadlineOf(plan.Year, plan.Month):dd.MM.yyyy} tarihine kadar düzenleyip yeniden gönderin."
                : $"{name} planınızı düzenleyip yeniden gönderin.") + $" Not: {note}" +
            (refunded > 0 ? $" Bu aydaki {refunded} günlük izniniz iade edildi." : ""), "/plan");

        await _audit.RecordAsync(reject ? AuditActions.WorkPlanRejected : AuditActions.WorkPlanRevisionRequested, nameof(MonthlyWorkPlan), plan.Id,
            $"{name} planı {(reject ? "reddedildi" : "için düzenleme istendi")}" + (refunded > 0 ? $"; {refunded} günlük izin iade edildi" : ""), ct: ct);
        await _uow.SaveChangesAsync(ct);

        return (await _plans.GetDetailAsync(planId, ct))!.ToDto(_settings);
    }

    /// <summary>Verilen günlerdeki geçerli izinleri iptal eder (hak iade edilir). İade edilen gün sayısı.</summary>
    private async Task<int> CancelLeavesOnAsync(int studentId, int year, int month, HashSet<DateOnly> days, string note, CancellationToken ct)
    {
        if (days.Count == 0) return 0;
        var leaves = await _leaves.SearchAsync(new LeaveSearchCriteria { StudentId = studentId, Year = year, Month = month, Status = LeaveStatus.Approved }, ct);
        var count = 0;
        foreach (var found in leaves.Where(l => days.Contains(l.StartDate)))
        {
            var leave = await _leaves.GetDetailAsync(found.Id, ct);
            if (leave is null) continue;
            leave.Status = LeaveStatus.Cancelled;
            leave.CancelledAt = _clock.UtcNow;
            leave.CancelledByUserId = _current.UserId;
            leave.CancelNote = note;
            count++;
        }
        return count;
    }

    private void AddRevision(MonthlyWorkPlan plan, WorkPlanAction action, string? note, IEnumerable<DateOnly> days)
    {
        var list = days.OrderBy(d => d).ToList();
        plan.Revisions.Add(new WorkPlanRevision
        {
            Action = action,
            Note = string.IsNullOrWhiteSpace(note) ? null : note,
            Days = string.Join(",", list.Select(d => d.ToString("yyyy-MM-dd"))),
            DayCount = list.Count,
            ByUserId = _current.UserId == 0 ? null : _current.UserId
        });
    }

    private async Task<WorkPlanDto> SaveAsync(StudentProfile student, MonthlyWorkPlan? plan, SaveWorkPlanRequest request, CancellationToken ct)
    {
        var month = await LoadMonthAsync(student, request.Year, request.Month, ct);

        var days = request.Days
            .Select(d => new PlannedDay(d.Date, d.Note?.Trim()))
            .ToList();

        var errors = WorkPlanRules.Validate(month, days, _settings);
        if (errors.Count > 0)
            throw new DomainValidationException(new Dictionary<string, string[]> { ["Days"] = errors.ToArray() });

        await EnsureLifetimeLimitAsync(student, request.Year, request.Month, days, ct);

        if (plan is null)
        {
            plan = new MonthlyWorkPlan { StudentProfileId = student.Id, Year = request.Year, Month = request.Month };
            await _plans.AddAsync(plan);
        }

        // Taslak → Gönderildi; düzenleme istenen ya da reddedilen plan yeniden gönderilince "Yeniden Gönderildi" olur.
        var wasRevision = plan.Status is WorkPlanStatus.RevisionRequested or WorkPlanStatus.Rejected;
        WorkPlanAction action;
        if (!request.Submit)
        {
            plan.Status = WorkPlanStatus.Draft;
            action = WorkPlanAction.DraftSaved;
        }
        else if (wasRevision)
        {
            plan.Status = WorkPlanStatus.Resubmitted;
            action = WorkPlanAction.Resubmitted;
        }
        else
        {
            plan.Status = WorkPlanStatus.Submitted;
            plan.SubmittedAt ??= _clock.UtcNow;
            action = WorkPlanAction.Submitted;
        }
        plan.StudentNote = request.StudentNote?.Trim();
        plan.LastSavedAt = _clock.UtcNow;

        ApplyDays(plan, days, month);
        AddRevision(plan, action, plan.StudentNote, days.Select(d => d.Date));

        await using var tx = await _uow.BeginTransactionAsync(ct);
        await _uow.SaveChangesAsync(ct);
        await _audit.RecordAsync(request.Submit ? AuditActions.WorkPlanSubmitted : AuditActions.WorkPlanSaved, nameof(MonthlyWorkPlan), plan.Id,
            $"{TurkishText.MonthYear(request.Year, request.Month)} planı {(request.Submit ? (wasRevision ? "yeniden gönderildi" : "gönderildi") : "taslak olarak kaydedildi")}, {days.Count} gün seçildi", ct: ct);
        await _uow.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return (await _plans.GetDetailAsync(plan.Id, ct))!.ToDto(_settings);
    }

    /// <summary>
    /// Üniversite hayatı boyunca en fazla <see cref="WorkPlanSettings.LifetimeMaxDays"/> iş günü çalışılabilir:
    /// çalışılmış günler + diğer planlardaki gelecek günler + bu plandaki gelecek günler sınırı aşamaz.
    /// </summary>
    private async Task EnsureLifetimeLimitAsync(StudentProfile student, int year, int month, List<PlannedDay> days, CancellationToken ct)
    {
        var today = _clock.Today;
        var figures = await LifetimeAsync(student, ct, exceptYear: year, exceptMonth: month);
        var workedDates = await WorkedDatesAsync(student, ct);
        var upcomingHere = days.Count(d => d.Date >= today && !workedDates.Contains(d.Date));
        var total = figures.WorkedDays + figures.UpcomingPlannedDays + upcomingHere;

        if (total > figures.Limit)
        {
            var available = Math.Max(0, figures.Limit - figures.WorkedDays - figures.UpcomingPlannedDays);
            throw new DomainValidationException("Days",
                $"Üniversite hayatı boyunca en fazla {figures.Limit} iş günü çalışılabilir. Çalışılan: {figures.WorkedDays} gün, " +
                $"diğer planlarda bekleyen: {figures.UpcomingPlannedDays} gün; bu ay en fazla {available} gün seçebilirsiniz.");
        }
    }

    private async Task<WorkLifetimeDto> LifetimeAsync(StudentProfile student, CancellationToken ct, int? exceptYear = null, int? exceptMonth = null)
    {
        var today = _clock.Today;
        var studentId = student.Id;

        var workedDates = await WorkedDatesAsync(student, ct);
        var worked = workedDates.Count;

        var upcoming = (await _plans.ListByStudentAsync(studentId, ct))
            .Where(p => p.Status.IsEffective())
            .Where(p => !(p.Year == exceptYear && p.Month == exceptMonth))
            .SelectMany(p => p.Days)
            .Count(d => d.Date >= today && !workedDates.Contains(d.Date));

        return new WorkLifetimeDto
        {
            StudentId = studentId,
            Limit = _settings.LifetimeMaxDays,
            WorkedDays = worked,
            UpcomingPlannedDays = upcoming,
            RemainingDays = Math.Max(0, _settings.LifetimeMaxDays - worked)
        };
    }

    /// <summary>
    /// İptal edilmemiş devam kaydı olan günler (sabah ve akşam okutması aynı gün sayılır). Önceki yıllarda
    /// programa katılmış öğrencinin eski dönemlerindeki günleri de sayılır.
    /// </summary>
    private Task<HashSet<DateOnly>> WorkedDatesAsync(StudentProfile student, CancellationToken ct)
        => _attendance.GetWorkedDatesOfUserAsync(student.UserId, ct);

    private void ApplyDays(MonthlyWorkPlan plan, List<PlannedDay> days, PlanMonth month)
    {
        var requested = days.ToDictionary(d => d.Date);

        _plans.RemoveDays(plan.Days.Where(d => !requested.ContainsKey(d.Date)).ToList());

        foreach (var day in days)
        {
            var entity = plan.Days.FirstOrDefault(d => d.Date == day.Date);
            if (entity is null)
            {
                entity = new WorkPlanDay { Date = day.Date };
                plan.Days.Add(entity);
            }

            entity.Note = day.Note;
            entity.IsLessonDay = month.IsLessonDay(day.Date);
        }
    }

    private async Task<WorkPlanCalendarDto> BuildCalendarAsync(StudentProfile student, int year, int month, CancellationToken ct)
    {
        var planMonth = await LoadMonthAsync(student, year, month, ct);
        var plan = await _plans.GetWithDaysAsync(student.Id, year, month, ct);

        return new WorkPlanCalendarDto
        {
            Year = year,
            Month = month,
            PlanStatus = plan?.Status,
            ReviewNote = plan?.ReviewNote,
            CanEdit = student.IsActive && CanStudentEdit(plan, year, month),
            EditDeadline = DeadlineOf(year, month),
            CourseDaysSaved = CourseDayService.IsSaved(await _courseDays.GetByStudentAsync(student.Id, ct)),
            DailyHours = _settings.DailyHours,
            MinDaysPerWeek = _settings.MinDaysPerWeek,
            MaxDaysPerWeek = _settings.MaxDaysPerWeek,
            MaxDaysPerMonth = _settings.MaxDaysPerMonth,
            Days = planMonth.ToCalendar(plan)
        };
    }

    private async Task<PlanMonth> LoadMonthAsync(StudentProfile student, int year, int month, CancellationToken ct)
    {
        var first = new DateOnly(year, month, 1);
        var last = first.AddMonths(1).AddDays(-1);

        var holidays = await _holidays.GetBetweenAsync(first, last, ct);
        var examPeriods = await _examPeriods.GetOverlappingAsync(first.AddDays(-7), last.AddDays(7), ct);
        var courseDays = await _courseDays.GetByStudentAsync(student.Id, ct);
        var periods = student.Participations.Select(p => new ProgramPeriod(p.StartDate, p.EndDate));

        return new PlanMonth(year, month, holidays.Select(h => h.Date), examPeriods,
            courseDays, periods);
    }

    private void EnsureStudentMayEdit(MonthlyWorkPlan? plan, int year, int month, bool submit)
    {
        if (plan?.Status is WorkPlanStatus.Submitted or WorkPlanStatus.Resubmitted)
            throw new ConflictException("Plan gönderildi. Değişiklik gerekiyorsa fakülte sekreteri düzenleme isteyebilir ya da planı düzeltebilir.");
        if (plan?.Status == WorkPlanStatus.RevisionRequested)
        {
            // Düzenleme sürerken son gönderilen sürüm geçerli kalır; ara taslak tutulmaz, plan yeniden gönderilir.
            if (!submit)
                throw new ConflictException("Düzenleme istenen plan taslak olarak kaydedilemez; düzenleyip yeniden gönderin.");
            return;
        }

        if (plan?.Status == WorkPlanStatus.Rejected && !submit)
            throw new ConflictException("Reddedilen plan taslak olarak kaydedilemez; düzenleyip yeniden gönderin.");
        if (!CanStudentEdit(plan, year, month))
            throw new ConflictException("Bu ay için plan düzenleme süresi dolmuş veya henüz başlamamış.");
    }

    private bool CanStudentEdit(MonthlyWorkPlan? plan, int year, int month)
    {
        // Gönderilen plan öğrenci tarafından değiştirilemez; sekreter düzenleme isterse yeniden gönderilir.
        if (plan?.Status is WorkPlanStatus.Submitted or WorkPlanStatus.Resubmitted) return false;
        if (plan?.Status == WorkPlanStatus.RevisionRequested) return true;

        var today = _clock.Today;
        var opensOn = new DateOnly(year, month, 1).AddMonths(-1);
        return today >= opensOn && today <= DeadlineOf(year, month);
    }

    private DateOnly DeadlineOf(int year, int month)
    {
        var day = Math.Min(_settings.EditDeadlineDay, DateTime.DaysInMonth(year, month));
        return new DateOnly(year, month, day);
    }

    /// <summary>Geçmiş ayların planı yalnızca görüntülenir; sekreter de düzeltemez ya da düzenleme isteyemez.</summary>
    private void EnsureNotPastMonth(int year, int month)
    {
        var today = _clock.Today;
        if (year * 12 + month < today.Year * 12 + today.Month)
            throw new ConflictException($"{TurkishText.MonthYear(year, month)} geçmiş bir ay; planı yalnızca görüntülenebilir, düzeltilemez.");
    }

    private static void EnsureValidMonth(int year, int month)
    {
        if (year is < 2000 or > 2100 || month is < 1 or > 12)
            throw new DomainValidationException("Month", "Geçerli bir yıl ve ay giriniz.");
    }

    private async Task<StudentProfile> LoadMineAsync(CancellationToken ct)
        => await _students.GetDetailByUserIdAsync(_current.UserId, ct)
           ?? throw new NotFoundException("Öğrenci profiliniz bulunamadı.");

    private async Task<StudentProfile> LoadAsync(int studentId, CancellationToken ct)
    {
        var student = await _students.GetDetailAsync(studentId, ct)
            ?? throw new NotFoundException("Öğrenci bulunamadı.");
        EnsureCanView(student);
        return student;
    }

    private void EnsureCanView(StudentProfile student) => _current.EnsureCanView(student);
}
