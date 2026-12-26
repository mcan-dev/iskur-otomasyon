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
/// indirir, birim imzalatır; geri gelen çizelgedeki imzalar burada devam kaydına işlenir ve saat / ödeme raporlarına yansır.
/// </summary>
public class SignatureSheetService : ISignatureSheetService
{
    private static readonly CultureInfo Turkish = new("tr-TR");

    private readonly IWorkUnitRepository _units;
    private readonly IWorkPlanRepository _plans;
    private readonly IStudentRepository _students;
    private readonly ILeaveRepository _leaves;
    private readonly IAttendanceRecordRepository _records;
    private readonly IAttendanceSessionRepository _sessions;
    private readonly IUnitOfWork _uow;
    private readonly IClock _clock;
    private readonly IAuditService _audit;
    private readonly ICurrentUser _current;

    public SignatureSheetService(IWorkUnitRepository units, IWorkPlanRepository plans, IStudentRepository students, ILeaveRepository leaves,
        IAttendanceRecordRepository records, IAttendanceSessionRepository sessions, IUnitOfWork uow, IClock clock, IAuditService audit, ICurrentUser current)
    {
        _units = units;
        _plans = plans;
        _students = students;
        _leaves = leaves;
        _records = records;
        _sessions = sessions;
        _uow = uow;
        _clock = clock;
        _audit = audit;
        _current = current;
    }

    public async Task<SignatureSheetDto> GetAsync(int workUnitId, int year, int month, CancellationToken ct = default)
    {
        _current.RequireRole(UserRole.FacultyAdmin);
        if (year is < 2000 or > 2100 || month is < 1 or > 12)
            throw new DomainValidationException("Yıl veya ay geçersiz.");
        var unit = await LoadUnitAsync(workUnitId);

        var days = Enumerable.Range(1, DateTime.DaysInMonth(year, month)).Select(d => new DateOnly(year, month, d))
            .Where(d => !DayColumns.IsWeekend(d)).ToList();

        // O gün bu birimde görevli olduğu günler alınır: ay içinde birim değiştiren öğrenci iki çizelgede de doğru görünür.
        var plans = (await _plans.SearchAsync(new WorkPlanSearchCriteria { Year = year, Month = month, EffectiveOnly = true }, ct))
            .Select(p => (Student: p.StudentProfile, Days: p.Days.Select(d => d.Date).Where(d => InUnit(p.StudentProfile, unit.Id, d)).ToHashSet()))
            .Where(p => p.Days.Count > 0).ToList();
        var leaves = (await _leaves.SearchAsync(new LeaveSearchCriteria { Year = year, Month = month, Status = LeaveStatus.Approved }, ct))
            .Select(l => (l.StudentProfileId, l.StartDate)).ToHashSet();
        var attended = (await _records.SearchAsync(new AttendanceSearchCriteria { Year = year, Month = month }, ct))
            .Select(r => (r.StudentProfileId, r.Date)).ToHashSet();

        var planned = plans.Select(p => p.Student.Id).ToHashSet();
        var byName = StringComparer.Create(Turkish, ignoreCase: true);
        return new SignatureSheetDto
        {
            WorkUnitId = unit.Id,
            WorkUnitName = unit.Name,
            Year = year,
            Month = month,
            Days = days.Select(d => new SignatureDayDto { Date = d, Weekday = DayColumns.ShortName(d) }).ToList(),
            Students = plans.OrderBy(p => p.Student.User.FullName, byName).Select(p => new SignatureStudentDto
            {
                StudentId = p.Student.Id,
                FullName = p.Student.User.FullName,
                StudentNumber = p.Student.StudentNumber,
                DepartmentName = p.Student.Department.Name,
                Cells = days.Select(d => !p.Days.Contains(d) ? "Off"
                    : attended.Contains((p.Student.Id, d)) ? "Signed"
                    : leaves.Contains((p.Student.Id, d)) ? "Leave" : "Work").ToList()
            }).ToList(),
            WithoutPlan = (await _students.ListAsync(new StudentSearchCriteria { WorkUnitId = unit.Id, IsActive = true }, ct))
                .Where(s => !planned.Contains(s.Id)).Select(s => s.User.FullName).OrderBy(n => n, byName).ToList()
        };
    }

    public async Task<ReportFile> ExportAsync(int workUnitId, int year, int month, CancellationToken ct = default)
    {
        var data = await GetAsync(workUnitId, year, month, ct);
        if (data.Students.Count == 0)
            throw new DomainValidationException("Bu ay için bu birimde planı gönderilmiş öğrenci yok; çizelge hazırlanamadı.");

        const int fixedColumns = 3;
        var sheet = new XlsxSheet { Name = data.WorkUnitName, Landscape = true, FreezeRows = 5, FreezeColumns = 2, RepeatRows = (4, 5) };
        var width = fixedColumns + data.Days.Count;
        var lastColumn = XlsxWriter.ColumnName(width - 1);
        var monthName = $"{Turkish.DateTimeFormat.GetMonthName(month)} {year}";

        List<XlsxCell> Line(string text, CellStyle style)
            => Enumerable.Range(0, width).Select(i => new XlsxCell(i == 0 ? text : null, style)).ToList();

        sheet.Rows.Add(Line("İŞKUR GENÇLİK PROGRAMI İMZA ÇİZELGESİ", CellStyle.Title));
        sheet.Rows.Add(Line($"Birim: {data.WorkUnitName}     Ay: {monthName}     Teknoloji Fakültesi", CellStyle.Subtitle));
        sheet.Rows.Add(Line("Öğrenci yalnızca boş kutuları imzalar. Taralı günler çalışma günü değildir, imza atılmaz. İ: izinli.", CellStyle.Subtitle));
        sheet.Merges.AddRange(new[] { $"A1:{lastColumn}1", $"A2:{lastColumn}2", $"A3:{lastColumn}3", "A4:A5", "B4:B5", "C4:C5" });

        XlsxCell Head(object? v) => new(v, CellStyle.GridHeader);
        sheet.Rows.Add(new[] { Head("SIRA"), Head("ADI SOYADI"), Head("ÖĞRENCİ NO") }.Concat(data.Days.Select(d => Head(d.Date.Day))).ToList());
        sheet.Rows.Add(new[] { Head(null), Head(null), Head(null) }.Concat(data.Days.Select(d => Head(d.Weekday))).ToList());
        foreach (var (student, index) in data.Students.Select((s, i) => (s, i)))
            sheet.Rows.Add(new[]
                {
                    new XlsxCell(index + 1, CellStyle.GridCenter), new XlsxCell(student.FullName, CellStyle.GridText),
                    new XlsxCell(student.StudentNumber, CellStyle.GridCenter)
                }
                .Concat(student.Cells.Select(c => c switch
                {
                    "Off" => new XlsxCell(null, CellStyle.Hatched),
                    "Leave" => new XlsxCell("İ", CellStyle.Hatched),
                    _ => new XlsxCell(null, CellStyle.GridCenter)
                })).ToList());

        sheet.RowHeights[0] = 24;
        sheet.RowHeights[1] = sheet.RowHeights[2] = 18;
        for (var i = 0; i < data.Students.Count; i++) sheet.RowHeights[5 + i] = 34;   // imza sığacak yükseklik

        sheet.Rows.Add(new List<XlsxCell>());
        sheet.Rows.Add(Line("Birim yetkilisi (ad soyad, imza):", CellStyle.Subtitle));
        sheet.RowHeights[sheet.Rows.Count - 1] = 30;

        sheet.ColumnWidths.AddRange(new double[] { 6, 26, 13 });
        sheet.ColumnWidths.AddRange(data.Days.Select(_ => 7.0));

        await _audit.RecordAsync(AuditActions.ReportExported, nameof(WorkUnit), workUnitId, $"İmza çizelgesi; {data.WorkUnitName}; {monthName}", ct: ct);
        await _uow.SaveChangesAsync(ct);
        return new ReportFile(XlsxWriter.Write(sheet), ReportFileWriter.XlsxContentType, $"imza-cizelgesi-{Slug(data.WorkUnitName)}-{year}-{month:00}.xlsx");
    }

    public async Task<SignatureSheetDto> SaveSignaturesAsync(int workUnitId, SaveSignaturesRequest request, CancellationToken ct = default)
    {
        var sheet = await GetAsync(workUnitId, request.Year, request.Month, ct);
        var today = _clock.Today;
        var states = sheet.Students.SelectMany(s => s.Cells.Select((c, i) => (Key: (s.StudentId, sheet.Days[i].Date), State: c)))
            .ToDictionary(x => x.Key, x => x.State);
        var changes = request.Changes.GroupBy(c => (c.StudentId, c.Date)).Select(g => g.Last()).ToList();

        var errors = new ValidationErrors();
        foreach (var c in changes)
        {
            var state = states.GetValueOrDefault((c.StudentId, c.Date));
            if (state is null or "Off") errors.Add(nameof(request.Changes), $"{c.Date:dd.MM.yyyy} bu öğrencinin çalışma günü değil.");
            else if (state == "Leave" && c.Signed) errors.Add(nameof(request.Changes), $"{c.Date:dd.MM.yyyy} öğrenci izinli.");
            else if (c.Date > today) errors.Add(nameof(request.Changes), $"{c.Date:dd.MM.yyyy} henüz gelmedi; imza işlenemez.");
        }
        errors.ThrowIfAny();

        await using var tx = await _uow.BeginTransactionAsync(ct);

        var toSign = changes.Where(c => c.Signed && states[(c.StudentId, c.Date)] == "Work").ToList();
        foreach (var group in toSign.GroupBy(c => c.Date))
        {
            var session = await SessionForAsync(group.Key, ct);
            foreach (var c in group)
            {
                var plan = await _plans.GetWithDaysAsync(c.StudentId, c.Date.Year, c.Date.Month, ct);
                await _records.AddAsync(new AttendanceRecord
                {
                    StudentProfileId = c.StudentId,
                    AttendanceSession = session,
                    Date = c.Date,
                    CheckedInAt = _clock.UtcNow,
                    WorkPlanDayId = plan?.Days.FirstOrDefault(d => d.Date == c.Date)?.Id,
                    IsManual = true,
                    ManualReason = $"İmza çizelgesi: {sheet.WorkUnitName}",
                    CreatedByUserId = _current.UserId
                });
            }
        }

        var toRemove = changes.Where(c => !c.Signed && states[(c.StudentId, c.Date)] == "Signed").ToList();
        foreach (var c in toRemove)
            foreach (var found in await _records.SearchAsync(new AttendanceSearchCriteria { StudentId = c.StudentId, Date = c.Date }, ct))
            {
                var record = (await _records.GetDetailAsync(found.Id, ct))!;
                record.VoidedAt = _clock.UtcNow;
                record.VoidedByUserId = _current.UserId;
                record.VoidReason = "İmza çizelgesinden kaldırıldı";
            }

        await _audit.RecordAsync(AuditActions.SignaturesSaved, nameof(WorkUnit), workUnitId,
            $"{sheet.WorkUnitName}, {request.Month:00}.{request.Year}: {toSign.Count} imza işlendi, {toRemove.Count} imza kaldırıldı.", ct: ct);
        await _uow.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return await GetAsync(workUnitId, request.Year, request.Month, ct);
    }

    /// <summary>Devam kaydı bir oturuma bağlıdır; imzalar o günün "İmza çizelgesi" oturumunda toplanır.</summary>
    private async Task<AttendanceSession> SessionForAsync(DateOnly date, CancellationToken ct)
    {
        const string title = "İmza çizelgesi";
        var existing = (await _sessions.ListAsync(date, date, null, ct)).FirstOrDefault(s => s.Title == title);
        if (existing is not null) return (await _sessions.GetDetailAsync(existing.Id, ct))!;
        var session = new AttendanceSession
        {
            Date = date, StartTime = new TimeOnly(8, 0), EndTime = new TimeOnly(17, 0), Title = title,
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
