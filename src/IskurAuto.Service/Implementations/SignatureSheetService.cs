using System.Globalization;
using IskurAuto.Core.Constants;
using IskurAuto.Core.Entities;
using IskurAuto.Core.Enums;
using IskurAuto.Core.Exceptions;
using IskurAuto.Core.Interfaces;
using IskurAuto.Core.Models;
using IskurAuto.Service.Abstractions;
using IskurAuto.Service.Attendance;
using IskurAuto.Service.Common;
using IskurAuto.Service.DTOs;
using IskurAuto.Service.Interfaces;
using IskurAuto.Service.Reports;

namespace IskurAuto.Service.Implementations;

/// <summary>
/// Fakülte dışındaki birimlerde (ör. Bilgi İşlem) çalışan öğrencilerin devamı imzayla izlenir. Sekreter ayın çizelgesini
/// indirir, birim imzalatır. Günler elle seçilmez: öğrencinin planından gelir. İmzalı çizelge dönünce geçmiş çalışma günleri
/// topluca devam kaydına işlenir; izinli ve devamsızlık girilmiş günler atlanır.
/// </summary>
public class SignatureSheetService : ISignatureSheetService
{
    private const string SheetTitle = "İmza çizelgesi";
    private static readonly CultureInfo Turkish = new("tr-TR");

    /// <summary>Öğrencinin çizelgedeki bir çalışma günü.</summary>
    private sealed record SheetDay(WorkPlanDay Plan, AttendanceRecord? Record, bool OnLeave, bool Absent)
    {
        public DateOnly Date => Plan.Date;
        public bool FromSheet => Record is { IsManual: true, ManualReason: not null } r && r.ManualReason.StartsWith(SheetTitle, StringComparison.Ordinal);
        public bool ToRecord(DateOnly today) => Record is null && !OnLeave && !Absent && Date <= today;

        /// <summary>İmzalar işlendikten sonra o güne izin ya da devamsızlık girilmişse kayıt geri alınır.</summary>
        public bool ToRemove => FromSheet && (OnLeave || Absent);
    }

    private sealed record Sheet(WorkUnit Unit, List<(StudentProfile Student, List<SheetDay> Days)> Rows);

    private readonly IWorkUnitRepository _units;
    private readonly IWorkPlanRepository _plans;
    private readonly IStudentRepository _students;
    private readonly ILeaveRepository _leaves;
    private readonly IAbsenceRepository _absences;
    private readonly IAttendanceRecordRepository _records;
    private readonly IAttendanceSessionRepository _sessions;
    private readonly IUnitOfWork _uow;
    private readonly IClock _clock;
    private readonly IAuditService _audit;
    private readonly ICurrentUser _current;

    public SignatureSheetService(IWorkUnitRepository units, IWorkPlanRepository plans, IStudentRepository students, ILeaveRepository leaves,
        IAbsenceRepository absences, IAttendanceRecordRepository records, IAttendanceSessionRepository sessions, IUnitOfWork uow, IClock clock, IAuditService audit, ICurrentUser current)
    {
        _units = units;
        _plans = plans;
        _students = students;
        _leaves = leaves;
        _absences = absences;
        _records = records;
        _sessions = sessions;
        _uow = uow;
        _clock = clock;
        _audit = audit;
        _current = current;
    }

    public async Task<SignatureSheetDto> GetAsync(int workUnitId, int year, int month, CancellationToken ct = default)
    {
        var sheet = await LoadAsync(workUnitId, year, month, ct);
        var planned = sheet.Rows.Select(r => r.Student.Id).ToHashSet();
        var withoutPlan = (await _students.ListAsync(new StudentSearchCriteria { WorkUnitId = workUnitId, IsActive = true }, ct))
            .Where(s => !planned.Contains(s.Id)).Select(s => (Student: s, Days: new List<SheetDay>()));

        return new SignatureSheetDto
        {
            WorkUnitId = sheet.Unit.Id,
            WorkUnitName = sheet.Unit.Name,
            Year = year,
            Month = month,
            PendingDays = sheet.Rows.SelectMany(r => r.Days).Count(d => d.ToRecord(_clock.Today) || d.ToRemove),
            Students = sheet.Rows.Concat(withoutPlan).OrderBy(r => r.Student.User.FullName, ByName).Select(r => new SignatureStudentDto
            {
                StudentId = r.Student.Id,
                FullName = r.Student.User.FullName,
                StudentNumber = r.Student.StudentNumber,
                DepartmentName = r.Student.Department.Name,
                HasPlan = r.Days.Count > 0,
                WorkDays = r.Days.Count(d => !d.OnLeave),
                LeaveDays = r.Days.Count(d => d.OnLeave),
                RecordedDays = r.Days.Count(d => d.Record is not null && !d.OnLeave)
            }).ToList()
        };
    }

    private static StringComparer ByName => StringComparer.Create(Turkish, ignoreCase: true);

    private async Task<Sheet> LoadAsync(int workUnitId, int year, int month, CancellationToken ct)
    {
        _current.RequireRole(UserRole.FacultyAdmin);
        if (year is < 2000 or > 2100 || month is < 1 or > 12)
            throw new DomainValidationException("Yıl veya ay geçersiz.");
        var unit = await LoadUnitAsync(workUnitId);

        var leaves = (await _leaves.SearchAsync(new LeaveSearchCriteria { Year = year, Month = month, Status = LeaveStatus.Approved }, ct))
            .Select(l => (l.StudentProfileId, l.StartDate)).ToHashSet();
        var absences = (await _absences.SearchAsync(new AbsenceSearchCriteria { Year = year, Month = month }, ct))
            .Where(a => !a.IsRevoked).Select(a => (a.StudentProfileId, a.Date)).ToHashSet();
        var records = (await _records.SearchAsync(new AttendanceSearchCriteria { Year = year, Month = month }, ct))
            .GroupBy(r => (r.StudentProfileId, r.Date)).ToDictionary(g => g.Key, g => g.OrderBy(r => r.IsManual).First());   // karekod kaydı önce gelir

        // O gün bu birimde görevli olduğu günler alınır: ay içinde birim değiştiren öğrenci iki çizelgede de doğru görünür.
        var rows = (await _plans.SearchAsync(new WorkPlanSearchCriteria { Year = year, Month = month, EffectiveOnly = true }, ct))
            .Select(p => (Student: p.StudentProfile, Days: p.Days.Where(d => InUnit(p.StudentProfile, unit.Id, d.Date)).OrderBy(d => d.Date)
                .Select(d => (Day: d, Key: (p.StudentProfileId, d.Date)))
                .Select(x => new SheetDay(x.Day, records.GetValueOrDefault(x.Key), leaves.Contains(x.Key), absences.Contains(x.Key))).ToList()))
            .Where(r => r.Days.Count > 0)
            .OrderBy(r => r.Student.User.FullName, ByName).ToList();
        return new Sheet(unit, rows);
    }

    public async Task<ReportFile> ExportAsync(int workUnitId, int year, int month, CancellationToken ct = default)
    {
        var data = await LoadAsync(workUnitId, year, month, ct);
        if (data.Rows.Count == 0)
            throw new DomainValidationException("Bu ay için bu birimde planı gönderilmiş öğrenci yok; çizelge hazırlanamadı.");

        var days = Enumerable.Range(1, DateTime.DaysInMonth(year, month)).Select(d => new DateOnly(year, month, d))
            .Where(d => !DayColumns.IsWeekend(d)).ToList();
        const int fixedColumns = 3;
        var sheet = new XlsxSheet { Name = data.Unit.Name, Landscape = true, FreezeRows = 5, FreezeColumns = 2, RepeatRows = (4, 5) };
        var width = fixedColumns + days.Count;
        var lastColumn = XlsxWriter.ColumnName(width - 1);
        var monthName = $"{Turkish.DateTimeFormat.GetMonthName(month)} {year}";

        List<XlsxCell> Line(string text, CellStyle style)
            => Enumerable.Range(0, width).Select(i => new XlsxCell(i == 0 ? text : null, style)).ToList();

        sheet.Rows.Add(Line("İŞKUR GENÇLİK PROGRAMI İMZA ÇİZELGESİ", CellStyle.Title));
        sheet.Rows.Add(Line($"Birim: {data.Unit.Name}     Ay: {monthName}     Teknoloji Fakültesi", CellStyle.Subtitle));
        sheet.Rows.Add(Line("Öğrenci yalnızca boş kutuları imzalar. Taralı günler çalışma günü değildir, imza atılmaz. İ: izinli.", CellStyle.Subtitle));
        sheet.Merges.AddRange(new[] { $"A1:{lastColumn}1", $"A2:{lastColumn}2", $"A3:{lastColumn}3", "A4:A5", "B4:B5", "C4:C5" });

        XlsxCell Head(object? v) => new(v, CellStyle.GridHeader);
        sheet.Rows.Add(new[] { Head("SIRA"), Head("ADI SOYADI"), Head("ÖĞRENCİ NO") }.Concat(days.Select(d => Head(d.Day))).ToList());
        sheet.Rows.Add(new[] { Head(null), Head(null), Head(null) }.Concat(days.Select(d => Head(DayColumns.ShortName(d)))).ToList());
        foreach (var (row, index) in data.Rows.Select((r, i) => (r, i)))
        {
            var byDate = row.Days.ToDictionary(d => d.Date);
            sheet.Rows.Add(new[]
                {
                    new XlsxCell(index + 1, CellStyle.GridCenter), new XlsxCell(row.Student.User.FullName, CellStyle.GridText),
                    new XlsxCell(row.Student.StudentNumber, CellStyle.GridCenter)
                }
                .Concat(days.Select(date => !byDate.TryGetValue(date, out var d) ? new XlsxCell(null, CellStyle.Hatched)
                    : d.OnLeave ? new XlsxCell("İ", CellStyle.Hatched)
                    : new XlsxCell(null, CellStyle.GridCenter))).ToList());
        }

        sheet.RowHeights[0] = 24;
        sheet.RowHeights[1] = sheet.RowHeights[2] = 18;
        for (var i = 0; i < data.Rows.Count; i++) sheet.RowHeights[5 + i] = 34;   // imza sığacak yükseklik

        sheet.Rows.Add(new List<XlsxCell>());
        sheet.Rows.Add(Line("Birim yetkilisi (ad soyad, imza):", CellStyle.Subtitle));
        sheet.RowHeights[sheet.Rows.Count - 1] = 30;

        sheet.ColumnWidths.AddRange(new double[] { 6, 26, 13 });
        sheet.ColumnWidths.AddRange(days.Select(_ => 7.0));

        await _audit.RecordAsync(AuditActions.ReportExported, nameof(WorkUnit), workUnitId, $"İmza çizelgesi; {data.Unit.Name}; {monthName}", ct: ct);
        await _uow.SaveChangesAsync(ct);
        return new ReportFile(XlsxWriter.Write(sheet), ReportFileWriter.XlsxContentType, $"imza-cizelgesi-{Slug(data.Unit.Name)}-{year}-{month:00}.xlsx");
    }

    public async Task<SignatureSheetDto> RecordAsync(int workUnitId, int year, int month, CancellationToken ct = default)
    {
        var sheet = await LoadAsync(workUnitId, year, month, ct);
        var days = sheet.Rows.SelectMany(r => r.Days.Select(d => (r.Student.Id, Day: d))).ToList();
        var toRecord = days.Where(x => x.Day.ToRecord(_clock.Today)).ToList();
        var toRemove = days.Where(x => x.Day.ToRemove).ToList();
        if (toRecord.Count + toRemove.Count == 0)
            throw new DomainValidationException("İşlenecek yeni gün yok.");

        await using var tx = await _uow.BeginTransactionAsync(ct);
        foreach (var group in toRecord.GroupBy(x => x.Day.Date))
        {
            var session = await SessionForAsync(group.Key, ct);
            foreach (var (studentId, day) in group)
                await _records.AddAsync(new AttendanceRecord
                {
                    StudentProfileId = studentId,
                    AttendanceSession = session,
                    Date = day.Date,
                    CheckedInAt = _clock.UtcNow,
                    WorkPlanDayId = day.Plan.Id,
                    IsManual = true,
                    ManualReason = $"{SheetTitle}: {sheet.Unit.Name}",
                    CreatedByUserId = _current.UserId
                });
        }
        foreach (var (_, day) in toRemove)
        {
            var record = (await _records.GetDetailAsync(day.Record!.Id, ct))!;
            record.VoidedAt = _clock.UtcNow;
            record.VoidedByUserId = _current.UserId;
            record.VoidReason = "O güne izin ya da devamsızlık girildi";
        }

        await _audit.RecordAsync(AuditActions.SignaturesSaved, nameof(WorkUnit), workUnitId,
            $"{sheet.Unit.Name}, {month:00}.{year}: {toRecord.Count} gün işlendi, {toRemove.Count} gün geri alındı.", ct: ct);
        await _uow.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return await GetAsync(workUnitId, year, month, ct);
    }

    /// <summary>Devam kaydı bir oturuma bağlıdır; imzalar o günün "İmza çizelgesi" oturumunda toplanır.</summary>
    private async Task<AttendanceSession> SessionForAsync(DateOnly date, CancellationToken ct)
    {
        var existing = (await _sessions.ListAsync(date, date, null, ct)).FirstOrDefault(s => s.Title == SheetTitle);
        if (existing is not null) return (await _sessions.GetDetailAsync(existing.Id, ct))!;
        var session = new AttendanceSession
        {
            Date = date, StartTime = new TimeOnly(8, 0), EndTime = new TimeOnly(17, 0), Title = SheetTitle,
            SecretKey = QrToken.NewSecret(), CreatedByUserId = _current.UserId, ClosedAt = _clock.UtcNow
        };
        await _sessions.AddAsync(session);
        return session;
    }

    private async Task<WorkUnit> LoadUnitAsync(int id)
    {
        var unit = await _units.GetByIdAsync(id) ?? throw new NotFoundException("Birim bulunamadı.");
        if (!unit.IsExternal)
            throw new DomainValidationException("WorkUnitId", "Bu birim fakülte içinde; devamı karekodla izlenir. İmza çizelgesi için birimi \"fakülte dışı\" olarak işaretleyin.");
        return unit;
    }

    private static bool InUnit(StudentProfile s, int unitId, DateOnly date)
        => s.UnitAssignments.Where(u => u.StartDate <= date && (u.EndDate is null || u.EndDate >= date))
            .OrderByDescending(u => u.StartDate).ThenByDescending(u => u.Id).FirstOrDefault()?.WorkUnitId == unitId;

    private static string Slug(string name)
    {
        var plain = name.ToLower(Turkish).Replace('ı', 'i').Replace('ş', 's').Replace('ğ', 'g').Replace('ü', 'u').Replace('ö', 'o').Replace('ç', 'c');
        return string.Join('-', new string(plain.Select(c => char.IsAsciiLetterOrDigit(c) ? c : ' ').ToArray()).Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }
}
