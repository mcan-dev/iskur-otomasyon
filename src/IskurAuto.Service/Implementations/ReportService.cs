using System.Globalization;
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
using IskurAuto.Service.Leaves;
using IskurAuto.Service.Reports;

namespace IskurAuto.Service.Implementations;

public class ReportService : IReportService
{
    private static readonly string[] MonthNames =
        { "Ocak", "Şubat", "Mart", "Nisan", "Mayıs", "Haziran", "Temmuz", "Ağustos", "Eylül", "Ekim", "Kasım", "Aralık" };

    private static readonly string[] ShortMonthNames =
        { "Oca", "Şub", "Mar", "Nis", "May", "Haz", "Tem", "Ağu", "Eyl", "Eki", "Kas", "Ara" };

    private readonly IStudentRepository _students;
    private readonly IWorkPlanRepository _plans;
    private readonly IAttendanceRecordRepository _records;
    private readonly ILeaveRepository _leaves;
    private readonly IAbsenceRepository _absences;
    private readonly IStudentTaskRepository _tasks;
    private readonly ILeavePolicyProvider _policy;
    private readonly WorkPlanSettings _settings;
    private readonly IUnitOfWork _uow;
    private readonly IClock _clock;
    private readonly IAuditService _audit;
    private readonly ICurrentUser _current;
    private readonly IProgramTermRepository _terms;

    public ReportService(IStudentRepository students, IWorkPlanRepository plans, IAttendanceRecordRepository records,
        ILeaveRepository leaves, IAbsenceRepository absences, IStudentTaskRepository tasks, ILeavePolicyProvider policy,
        WorkPlanSettings settings, IUnitOfWork uow, IClock clock, IAuditService audit, ICurrentUser current,
        IProgramTermRepository terms)
    {
        _students = students;
        _plans = plans;
        _records = records;
        _leaves = leaves;
        _absences = absences;
        _tasks = tasks;
        _policy = policy;
        _settings = settings;
        _uow = uow;
        _clock = clock;
        _audit = audit;
        _current = current;
        _terms = terms;
    }

    /// <summary>Ekranda gösterilen rapor: IBAN kısıtlı görünür (tam IBAN yalnızca Excel/CSV dökümünde).</summary>
    public async Task<ReportTable> GetAsync(ReportKind kind, ReportQuery query, CancellationToken ct = default)
    {
        var table = await BuildAsync(kind, query, ct);
        var ibanColumn = table.Columns.ToList().IndexOf("IBAN");
        if (ibanColumn < 0) return table;

        return new ReportTable
        {
            Title = table.Title,
            Columns = table.Columns,
            Note = table.Note,
            DayColumns = table.DayColumns,
            Rows = table.Rows.Select(r => (IReadOnlyList<object?>)r.Select((cell, i) =>
                i == ibanColumn && cell is string iban ? PersonalDataMasker.MaskIban(iban) : cell).ToList()).ToList()
        };
    }

    private async Task<ReportTable> BuildAsync(ReportKind kind, ReportQuery query, CancellationToken ct)
    {
        Authorize(kind);
        Validate(kind, query);

        var scope = BuildScope(kind, query);
        var students = await _students.ListAsync(scope, ct);

        var table = kind switch
        {
            ReportKind.MonthlyWork => await MonthlyWorkAsync(query, scope, students, ct),
            ReportKind.YearlyWork => await YearlyWorkAsync(query, scope, students, ct),
            ReportKind.LeaveAndAbsence => await BalanceReportAsync(kind, query, scope, students, _ => true, ct),
            ReportKind.NearLeaveLimit => await BalanceReportAsync(kind, query, scope, students, IsNearLimit, ct),
            ReportKind.TerminationReview => await BalanceReportAsync(kind, query, scope, students, IsOverLimit, ct),
            ReportKind.Advisor => await AdvisorReportAsync(query, scope, students, ct),
            ReportKind.StudentList => StudentList(students),
            ReportKind.MonthlyStatement => await MonthlyStatementAsync(query, scope, students, ct),
            ReportKind.DetailedTimesheet => await DetailedTimesheetAsync(query, scope, students, ct),
            ReportKind.PaymentSummary => await PaymentSummaryAsync(query, scope, students, ct),
            ReportKind.WorkDates => await WorkDatesAsync(query, scope, students, ct),
            _ => throw new DomainValidationException(nameof(kind), "Bilinmeyen rapor türü.")
        };

        if (kind is ReportKind.MonthlyStatement or ReportKind.DetailedTimesheet or ReportKind.PaymentSummary or ReportKind.WorkDates)
        {
            await _audit.RecordAsync(AuditActions.ReportViewed, nameof(ReportKind), details: $"{TurkishText.Report(kind)}; {table.Rows.Count} satır", ct: ct);
            await _uow.SaveChangesAsync(ct);
        }

        return table;
    }

    public async Task<ReportFile> ExportAsync(ReportKind kind, ReportQuery query, ReportFormat format, CancellationToken ct = default)
    {
        // Döküm dosyası: IBAN tam yazılır (yalnızca fakülte sekreteri bu raporu indirebilir).
        var table = await BuildAsync(kind, query, ct);

        await _audit.RecordAsync(AuditActions.ReportExported, nameof(ReportKind),
            details: $"{TurkishText.Report(kind)}; {(format == ReportFormat.Csv ? "CSV" : "Excel")}; {table.Rows.Count} satır", ct: ct);
        await _uow.SaveChangesAsync(ct);

        var extension = format == ReportFormat.Csv ? "csv" : "xlsx";
        if (kind is ReportKind.PaymentSummary or ReportKind.WorkDates)
        {
            var name = kind == ReportKind.PaymentSummary ? "odeme-ozeti" : "calisma-tarihleri";
            var suffix = query.Month is int pm ? $"{query.Year}-{pm:00}" : "donem";
            return format == ReportFormat.Csv
                ? new ReportFile(ReportFileWriter.ToCsv(table), ReportFileWriter.CsvContentType, $"{name}-{suffix}.{extension}")
                : new ReportFile(ReportFileWriter.ToXlsx(table), ReportFileWriter.XlsxContentType, $"{name}-{suffix}.{extension}");
        }

        var period = query.Year is int year ? $"-{year}{(query.Month is int m ? $"-{m:00}" : "")}" : "";
        return format switch
        {
            ReportFormat.Csv => new ReportFile(ReportFileWriter.ToCsv(table), ReportFileWriter.CsvContentType, $"{kind}{period}.csv"),
            ReportFormat.Xlsx => new ReportFile(ReportFileWriter.ToXlsx(table), ReportFileWriter.XlsxContentType, $"{kind}{period}.xlsx"),
            _ => throw new DomainValidationException(nameof(format), "Desteklenmeyen dosya biçimi.")
        };
    }

    // ── Yetki ve kapsam ──────────────────────────────────────────────────────

    // Raporların tamamı (ay sonu dökümü dahil) yalnızca fakülte sekreteri / dekanlık içindir.
    private void Authorize(ReportKind kind) => _current.RequireRole(UserRole.FacultyAdmin);

    private static void Validate(ReportKind kind, ReportQuery query)
    {
        var errors = new ValidationErrors();

        // Ödeme özeti: ay seçilmezse dönemin tamamı alınır.
        var needsYear = kind is not (ReportKind.StudentList or ReportKind.PaymentSummary) || query.Month is not null;
        var needsMonth = kind is ReportKind.WorkDates or ReportKind.MonthlyWork or ReportKind.MonthlyStatement or ReportKind.DetailedTimesheet;

        if (needsYear && query.Year is null) errors.Add(nameof(query.Year), "Yıl seçmelisiniz.");
        if (needsMonth && query.Month is null) errors.Add(nameof(query.Month), "Ay seçmelisiniz.");
        errors.ThrowIfAny();
    }

    /// <summary>Kullanıcının seçtiği filtrelerden öğrenci kapsamı kurulur.</summary>
    private StudentSearchCriteria BuildScope(ReportKind kind, ReportQuery query)
    {
        var scope = new StudentSearchCriteria
        {
            StudentId = query.StudentId,
            DepartmentId = query.DepartmentId,
            AdvisorUserId = query.AdvisorUserId,
            IsActive = query.IsActive
        };

        if (kind is ReportKind.NearLeaveLimit or ReportKind.TerminationReview)
            scope.IsActive = true;

        return scope;
    }

    // ── Aylık ve yıllık çalışma ──────────────────────────────────────────────

    private async Task<ReportTable> MonthlyWorkAsync(ReportQuery query, StudentSearchCriteria scope,
        IReadOnlyList<StudentProfile> students, CancellationToken ct)
    {
        var (year, month) = (query.Year!.Value, query.Month!.Value);
        var figures = await LoadMonthAsync(year, month, scope, students, ct);

        var rows = students.Select(s =>
        {
            var f = figures[s.Id];
            return Row(s.StudentNumber, s.User.FullName, s.Department.Name, StatusText(s),
                f.PlannedDays, f.AttendedDays, f.LeaveDays, f.RecordedAbsenceDays, f.MissingDays, f.Hours);
        }).ToList();

        rows.Add(Row("", "TOPLAM", "", "",
            figures.Values.Sum(f => f.PlannedDays), figures.Values.Sum(f => f.AttendedDays),
            figures.Values.Sum(f => f.LeaveDays), figures.Values.Sum(f => f.RecordedAbsenceDays),
            figures.Values.Sum(f => f.MissingDays), figures.Values.Sum(f => f.Hours)));

        return new ReportTable
        {
            Title = $"Aylık çalışma raporu - {MonthNames[month - 1]} {year}",
            Columns = new[]
            {
                "Öğrenci No", "Ad Soyad", "Bölüm", "Durum", "Planlanan Gün", "Gerçekleşen Gün",
                "İzinli Gün", "Kayıtlı Devamsızlık", "Kayıt Yok", "Çalışma Saati"
            },
            Rows = rows
        };
    }

    private async Task<ReportTable> YearlyWorkAsync(ReportQuery query, StudentSearchCriteria scope,
        IReadOnlyList<StudentProfile> students, CancellationToken ct)
    {
        var year = query.Year!.Value;
        var months = new List<Dictionary<int, WorkFigures>>();
        for (var month = 1; month <= 12; month++)
            months.Add(await LoadMonthAsync(year, month, scope, students, ct));

        var rows = students.Select(s =>
        {
            var cells = new List<object?> { s.StudentNumber, s.User.FullName, s.Department.Name, StatusText(s) };
            cells.AddRange(months.Select(m => (object?)m[s.Id].Hours));
            cells.Add(months.Sum(m => m[s.Id].Hours));
            cells.Add(months.Sum(m => m[s.Id].AttendedDays));
            return (IReadOnlyList<object?>)cells;
        }).ToList();

        return new ReportTable
        {
            Title = $"Yıllık çalışma saati raporu - {year}",
            Columns = new[] { "Öğrenci No", "Ad Soyad", "Bölüm", "Durum" }
                .Concat(ShortMonthNames)
                .Concat(new[] { "Toplam Saat", "Gerçekleşen Gün" }).ToList(),
            Rows = rows
        };
    }

    private async Task<ReportTable> MonthlyStatementAsync(ReportQuery query, StudentSearchCriteria scope,
        IReadOnlyList<StudentProfile> students, CancellationToken ct)
    {
        var (year, month) = (query.Year!.Value, query.Month!.Value);
        var figures = await LoadMonthAsync(year, month, scope, students, ct);

        var rows = students
            .Where(s => figures[s.Id].PlannedDays > 0 || figures[s.Id].AttendedDays > 0)
            .Select(s =>
            {
                var f = figures[s.Id];
                return Row(s.NationalId, s.User.FullName, s.Iban, s.Department.Name,
                    s.CurrentUnitAssignment?.WorkUnit.Name ?? "", $"{MonthNames[month - 1]} {year}",
                    f.PlannedDays, f.AttendedDays, f.LeaveDays, f.RecordedAbsenceDays + f.MissingDays, f.Hours);
            }).ToList();

        return new ReportTable
        {
            Title = $"Ay sonu icmali - {MonthNames[month - 1]} {year}",
            Columns = new[]
            {
                "T.C. Kimlik No", "Ad Soyad", "IBAN", "Bölüm", "Çalışma Birimi", "Dönem",
                "Planlanan Gün", "Gerçekleşen Gün", "İzinli Gün", "Gelmedi", "Toplam Çalışma Saati"
            },
            Rows = rows
        };
    }

    /// <summary>Çalışılan bir gün: gönderilmiş planda olan ve devam kaydı bulunan gün (icmal ile aynı kural).</summary>
    private sealed record WorkedDay(DateOnly Date, DateTime CheckedInAt);

    /// <summary>Her öğrencinin çalıştığı günler. Ay seçilmediyse görüntülenen dönemin tamamı.</summary>
    private async Task<ILookup<int, WorkedDay>> LoadWorkedDaysAsync(ReportQuery query, StudentSearchCriteria scope, CancellationToken ct)
    {
        var (year, month) = query.Month is null ? ((int?)null, (int?)null) : (query.Year, query.Month);
        var planned = (await _plans.SearchAsync(new WorkPlanSearchCriteria
        {
            Year = year, Month = month, StudentId = scope.StudentId, DepartmentId = scope.DepartmentId,
            AdvisorUserId = scope.AdvisorUserId, EffectiveOnly = true
        }, ct)).SelectMany(p => p.Days.Select(d => (p.StudentProfileId, d.Date))).ToHashSet();

        var records = await _records.SearchAsync(new AttendanceSearchCriteria
        {
            Year = year, Month = month, StudentId = scope.StudentId, DepartmentId = scope.DepartmentId, AdvisorUserId = scope.AdvisorUserId
        }, ct);

        return records
            .Where(r => planned.Contains((r.StudentProfileId, r.Date)))
            .GroupBy(r => (r.StudentProfileId, r.Date))
            .Select(g => (g.Key.StudentProfileId, Day: new WorkedDay(g.Key.Date, g.Min(r => r.CheckedInAt))))
            .OrderBy(x => x.Day.Date)
            .ToLookup(x => x.StudentProfileId, x => x.Day);
    }

    private async Task<(Dictionary<int, ProgramTerm> Terms, string Period)> PeriodAsync(ReportQuery query,
        IReadOnlyList<StudentProfile> students, CancellationToken ct)
    {
        var terms = (await _terms.ListAsync(ct)).ToDictionary(t => t.Id);
        var period = query.Month is int month
            ? $"{MonthNames[month - 1]} {query.Year}"
            : students.Count > 0 && terms.TryGetValue(students[0].ProgramTermId, out var term) ? term.Name : "Dönem";
        return (terms, period);
    }

    /// <summary>Ödeme özeti: ödeme birimine gönderilen dosyanın sütunlarıyla aynı.</summary>
    private async Task<ReportTable> PaymentSummaryAsync(ReportQuery query, StudentSearchCriteria scope,
        IReadOnlyList<StudentProfile> students, CancellationToken ct)
    {
        var worked = await LoadWorkedDaysAsync(query, scope, ct);
        var (terms, period) = await PeriodAsync(query, students, ct);

        return new ReportTable
        {
            Title = $"Ödeme özeti - {period}",
            SheetName = "Ödeme özeti",
            Columns = new[] { "T.C. kimlik no", "Ad soyad", "Telefon", "IBAN", "Çalışma saati", "Ödenecek tutar (TL)" },
            Rows = students.Where(s => worked[s.Id].Any()).Select(s =>
            {
                var days = worked[s.Id].Count();
                return Row(s.NationalId, s.User.FullName, s.User.PhoneNumber ?? "", s.Iban,
                    days * _settings.DailyHours, days * terms[s.ProgramTermId].DailyWage);
            }).ToList()
        };
    }

    /// <summary>Çalışma tarihleri: öğrenci başına tek satır; ayın her günü için çalıştıysa 1, çalışmadıysa 0.</summary>
    private async Task<ReportTable> WorkDatesAsync(ReportQuery query, StudentSearchCriteria scope,
        IReadOnlyList<StudentProfile> students, CancellationToken ct)
    {
        var (year, month) = (query.Year!.Value, query.Month!.Value);
        var last = new DateOnly(year, month, DateTime.DaysInMonth(year, month));
        var worked = await LoadWorkedDaysAsync(query, scope, ct);
        var planned = (await _plans.SearchAsync(new WorkPlanSearchCriteria
        {
            Year = year, Month = month, StudentId = scope.StudentId, DepartmentId = scope.DepartmentId,
            AdvisorUserId = scope.AdvisorUserId, EffectiveOnly = true
        }, ct)).Select(p => p.StudentProfileId).ToHashSet();

        var rows = students.Where(s => planned.Contains(s.Id)).Select((s, index) =>
        {
            var days = worked[s.Id].Select(d => d.Date.Day).ToHashSet();
            var cells = new List<object?>
            {
                index + 1, s.NationalId ?? "", s.User.FullName, s.StudentNumber, s.Department.Name,
                s.IsEveningEducation ? "II. Öğretim" : "Örgün", UnitDuring(s, last)
            };
            cells.AddRange(Enumerable.Range(1, last.Day).Select(d => (object?)(days.Contains(d) ? 1 : 0)));
            cells.Add(days.Count);
            return (IReadOnlyList<object?>)cells;
        }).ToList();

        return new ReportTable
        {
            Title = $"Çalışma tarihleri - {MonthNames[month - 1]} {year}",
            SheetName = $"{MonthNames[month - 1]} {year}",
            Note = "1: çalıştı, 0: çalışmadı",
            DayColumns = DayColumns.ForMonth(year, month, first: 7, nameColumn: 2),
            Columns = new[] { "SIRA", "T.C. KİMLİK NO", "ADI SOYADI", "ÖĞRENCİ NO", "BÖLÜMÜ", "ÖĞRENİM", "ÇALIŞMA BİRİMİ" }
                .Concat(Enumerable.Range(1, last.Day).Select(d => d.ToString(CultureInfo.InvariantCulture)))
                .Append("TOPLAM").ToList(),
            Rows = rows
        };
    }

    /// <summary>Verilen tarihte (ya da ondan önce en son) çalıştığı birim.</summary>
    private static string UnitDuring(StudentProfile s, DateOnly date)
        => s.UnitAssignments.Where(u => u.StartDate <= date).OrderByDescending(u => u.StartDate).ThenByDescending(u => u.Id)
            .FirstOrDefault()?.WorkUnit.Name ?? "";

    /// <summary>
    /// Detaylı puantaj (rapor 10): her gün hücresinde 1 = çalıştı, İ = izinli, G = gelmedi; plansız ve henüz
    /// gelmemiş günler boş kalır. Sonda çalıştı / izinli / gelmedi toplamları. Kaynak, icmal ile aynı kayıtlardır.
    /// </summary>
    private async Task<ReportTable> DetailedTimesheetAsync(ReportQuery query, StudentSearchCriteria scope,
        IReadOnlyList<StudentProfile> students, CancellationToken ct)
    {
        var (year, month) = (query.Year!.Value, query.Month!.Value);
        var first = new DateOnly(year, month, 1);
        var dayCount = DateTime.DaysInMonth(year, month);
        var today = _clock.Today;

        var plans = (await _plans.SearchAsync(new WorkPlanSearchCriteria
        {
            Year = year, Month = month, StudentId = scope.StudentId, DepartmentId = scope.DepartmentId,
            AdvisorUserId = scope.AdvisorUserId, EffectiveOnly = true
        }, ct)).ToDictionary(p => p.StudentProfileId, p => p.Days.Select(d => d.Date).ToHashSet());
        var attended = (await _records.SearchAsync(new AttendanceSearchCriteria
        {
            Year = year, Month = month, StudentId = scope.StudentId, DepartmentId = scope.DepartmentId, AdvisorUserId = scope.AdvisorUserId
        }, ct)).ToLookup(r => r.StudentProfileId, r => r.Date);
        var leaves = (await _leaves.SearchAsync(new LeaveSearchCriteria
        {
            Year = year, Month = month, StudentId = scope.StudentId, DepartmentId = scope.DepartmentId,
            AdvisorUserId = scope.AdvisorUserId, Status = LeaveStatus.Approved
        }, ct)).ToLookup(l => l.StudentProfileId, l => l.StartDate);
        var absences = (await _absences.SearchAsync(new AbsenceSearchCriteria
        {
            Year = year, Month = month, StudentId = scope.StudentId, DepartmentId = scope.DepartmentId, AdvisorUserId = scope.AdvisorUserId
        }, ct)).Where(a => !a.IsRevoked).ToLookup(a => a.StudentProfileId, a => a.Date);

        var rows = new List<IReadOnlyList<object?>>();
        foreach (var s in students)
        {
            if (!plans.TryGetValue(s.Id, out var planned)) continue;
            var worked = attended[s.Id].ToHashSet();
            var onLeave = leaves[s.Id].ToHashSet();
            var absent = absences[s.Id].ToHashSet();

            var cells = new List<object?> { s.NationalId ?? "", s.User.FullName, s.Department.Name, s.CurrentUnitAssignment?.WorkUnit.Name ?? "" };
            int w = 0, l = 0, g = 0;
            for (var d = 0; d < dayCount; d++)
            {
                var date = first.AddDays(d);
                string code = "";
                if (planned.Contains(date))
                {
                    if (onLeave.Contains(date)) { code = "İ"; l++; }
                    else if (worked.Contains(date)) { code = "1"; w++; }
                    else if (absent.Contains(date) || date < today) { code = "G"; g++; }
                }
                cells.Add(code);
            }
            cells.Add(w);
            cells.Add(l);
            cells.Add(g);
            rows.Add(cells);
        }

        return new ReportTable
        {
            Title = $"Detaylı puantaj - {MonthNames[month - 1]} {year}",
            Note = "1: çalıştı, İ: izinli, G: gelmedi",
            DayColumns = DayColumns.ForMonth(year, month, first: 4, nameColumn: 1),
            Columns = new[] { "T.C. Kimlik No", "Ad Soyad", "Bölüm", "Çalışma Birimi" }
                .Concat(Enumerable.Range(1, dayCount).Select(d => d.ToString()))
                .Concat(new[] { "Çalıştı", "İzinli", "Gelmedi" }).ToList(),
            Rows = rows
        };
    }

    /// <summary>Verilen ay için her öğrencinin planlanan ve gerçekleşen çalışması; veri tek seferde toplu çekilir.</summary>
    private async Task<Dictionary<int, WorkFigures>> LoadMonthAsync(int year, int month, StudentSearchCriteria scope,
        IReadOnlyList<StudentProfile> students, CancellationToken ct)
    {
        var plans = (await _plans.SearchAsync(new WorkPlanSearchCriteria
        {
            Year = year, Month = month, StudentId = scope.StudentId, DepartmentId = scope.DepartmentId,
            AdvisorUserId = scope.AdvisorUserId, EffectiveOnly = true
        }, ct)).ToDictionary(p => p.StudentProfileId);

        var attended = (await _records.SearchAsync(new AttendanceSearchCriteria
        {
            Year = year, Month = month, StudentId = scope.StudentId, DepartmentId = scope.DepartmentId, AdvisorUserId = scope.AdvisorUserId
        }, ct)).ToLookup(r => r.StudentProfileId, r => r.Date);

        var first = new DateOnly(year, month, 1);
        var last = first.AddMonths(1).AddDays(-1);
        var leaves = (await _leaves.SearchAsync(new LeaveSearchCriteria
        {
            Year = year, StudentId = scope.StudentId, DepartmentId = scope.DepartmentId,
            AdvisorUserId = scope.AdvisorUserId, Status = LeaveStatus.Approved
        }, ct)).Where(l => l.StartDate <= last && l.EndDate >= first).ToLookup(l => l.StudentProfileId);

        var absences = (await _absences.SearchAsync(new AbsenceSearchCriteria
        {
            Year = year, Month = month, StudentId = scope.StudentId, DepartmentId = scope.DepartmentId, AdvisorUserId = scope.AdvisorUserId
        }, ct)).Where(a => !a.IsRevoked).ToLookup(a => a.StudentProfileId, a => a.Date);

        var today = _clock.Today;
        return students.ToDictionary(s => s.Id, s => WorkFigures.Compute(
            plans.GetValueOrDefault(s.Id),
            attended[s.Id].ToHashSet(),
            leaves[s.Id],
            absences[s.Id].ToHashSet(),
            today,
            _settings.DailyHours));
    }

    // ── İzin, devamsızlık ve ilişik kesme ────────────────────────────────────

    private static bool IsNearLimit(LeaveBalance b)
        => b.Warnings.Any(w => w is LeaveWarning.LeaveNearLimit);

    private static bool IsOverLimit(LeaveBalance b)
        => b.Warnings.Any(w => w is LeaveWarning.LeaveLimitExceeded);

    private async Task<ReportTable> BalanceReportAsync(ReportKind kind, ReportQuery query, StudentSearchCriteria scope,
        IReadOnlyList<StudentProfile> students, Func<LeaveBalance, bool> include, CancellationToken ct)
    {
        var year = query.Year!.Value;
        var policy = await _policy.GetAsync(ct);

        var leaves = (await _leaves.SearchAsync(new LeaveSearchCriteria
        {
            StudentId = scope.StudentId, DepartmentId = scope.DepartmentId, AdvisorUserId = scope.AdvisorUserId
        }, ct)).ToLookup(l => l.StudentProfileId);
        var absences = (await _absences.SearchAsync(new AbsenceSearchCriteria
        {
            StudentId = scope.StudentId, DepartmentId = scope.DepartmentId, AdvisorUserId = scope.AdvisorUserId
        }, ct)).ToLookup(a => a.StudentProfileId);

        var rows = students
            .Select(s => (Student: s, Balance: LeaveBalanceCalculator.Calculate(policy, leaves[s.Id], absences[s.Id], s.LeaveDayAllowance)))
            .Where(x => include(x.Balance))
            .Select(x => Row(x.Student.StudentNumber, x.Student.User.FullName, x.Student.Department.Name, StatusText(x.Student),
                x.Balance.Limit, x.Balance.Used, x.Balance.LeaveDays, x.Balance.AbsenceDays, x.Balance.Remaining,
                string.Join("; ", x.Balance.Warnings.Select(WarningText))))
            .ToList();

        var title = kind switch
        {
            ReportKind.NearLeaveLimit => $"İzin hakkı sınırına yaklaşan öğrenciler - {year}",
            ReportKind.TerminationReview => $"İlişik kesme değerlendirmesi gerektiren durumlar - {year}",
            _ => $"İzin ve devamsızlık raporu - {year}"
        };

        return new ReportTable
        {
            Title = title,
            Columns = new[]
            {
                "Öğrenci No", "Ad Soyad", "Bölüm", "Durum", "İzin Hakkı", "Kullanılan", "İzin Günü", "Devamsızlık Günü",
                "Kalan", "Uyarı"
            },
            Rows = rows
        };
    }

    private static string WarningText(LeaveWarning warning) => warning switch
    {
        LeaveWarning.LeaveNearLimit => "İzin hakkı bitmek üzere",
        LeaveWarning.LeaveLimitExceeded => "İzin hakkı aşıldı",
        _ => warning.ToString()
    };

    // ── Sorumlu personel ve öğrenci listeleri ────────────────────────────────────────

    private async Task<ReportTable> AdvisorReportAsync(ReportQuery query, StudentSearchCriteria scope,
        IReadOnlyList<StudentProfile> students, CancellationToken ct)
    {
        var tasks = await _tasks.SearchAsync(new StudentTaskSearchCriteria
        {
            StudentId = scope.StudentId, DepartmentId = scope.DepartmentId, AdvisorUserId = scope.AdvisorUserId, Year = query.Year
        }, ct);

        var advisorOf = students.ToDictionary(s => s.Id, s => s.CurrentAdvisorAssignment?.AdvisorUser.FullName ?? "Sorumlu personel atanmamış");
        var tasksByAdvisor = tasks.Where(t => advisorOf.ContainsKey(t.StudentProfileId)).ToLookup(t => advisorOf[t.StudentProfileId]);
        var today = _clock.Today;

        var rows = students
            .GroupBy(s => advisorOf[s.Id])
            .OrderBy(g => g.Key, StringComparer.Create(new CultureInfo("tr-TR"), ignoreCase: true))
            .Select(g =>
            {
                var advisorTasks = tasksByAdvisor[g.Key].ToList();
                return Row(g.Key, g.Count(s => s.IsActive), g.Count(s => !s.IsActive),
                    advisorTasks.Count(t => t.Status == StudentTaskStatus.Open),
                    advisorTasks.Count(t => t.Status == StudentTaskStatus.Completed),
                    advisorTasks.Count(t => t.Status == StudentTaskStatus.NotCompleted),
                    advisorTasks.Count(t => t.Status == StudentTaskStatus.Open && t.DueDate < today));
            }).ToList();

        return new ReportTable
        {
            Title = "Sorumlu personel bazında öğrenci ve görev raporu",
            Columns = new[] { "Sorumlu Personel", "Aktif Öğrenci", "Pasif Öğrenci", "Açık Görev", "Tamamlanan", "Tamamlanmayan", "Gecikmiş" },
            Rows = rows
        };
    }

    private static ReportTable StudentList(IReadOnlyList<StudentProfile> students)
    {
        var rows = students.Select(s =>
        {
            var latest = s.Participations.OrderByDescending(p => p.StartDate).FirstOrDefault();
            return Row(s.StudentNumber, s.User.FullName, s.Department.Name,
                s.CurrentUnitAssignment?.WorkUnit.Name ?? "",
                s.CurrentAdvisorAssignment?.AdvisorUser.FullName ?? "",
                s.RegistrationYear, latest?.StartDate, latest?.EndDate, StatusText(s));
        }).ToList();

        return new ReportTable
        {
            Title = "Öğrenci listesi",
            Columns = new[]
            {
                "Öğrenci No", "Ad Soyad", "Bölüm", "Çalışma Birimi", "Sorumlu Personel", "Kayıt Yılı",
                "Program Başlangıç", "Program Bitiş", "Durum"
            },
            Rows = rows
        };
    }

    private static string StatusText(StudentProfile student) => student.IsActive ? "Aktif" : "Pasif";

    private static IReadOnlyList<object?> Row(params object?[] cells) => cells;
}
