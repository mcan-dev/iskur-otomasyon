using IskurAuto.Core.Constants;
using IskurAuto.Core.Entities;
using IskurAuto.Core.Enums;
using IskurAuto.Core.Exceptions;
using IskurAuto.Core.Interfaces;
using IskurAuto.Service.Abstractions;
using IskurAuto.Service.Common;
using IskurAuto.Service.DTOs;
using IskurAuto.Service.Interfaces;
using IskurAuto.Service.Validation;

namespace IskurAuto.Service.Implementations;

/// <summary>
/// Program dönemleri (akademik yıllar: 2026 → "2026-2027 dönemi"). Yeni dönem başlatıldığında personel, bölüm, birim, tatil ve ayarlar aynen kalır;
/// öğrenciler ve öğrenciye bağlı tüm işlemler döneme ait olduğu için yeni dönem boş başlar. Önceki dönem
/// silinmez, arşive geçer: seçildiğinde aynen görüntülenir, değiştirilemez.
/// </summary>
public class ProgramTermService : IProgramTermService
{
    private readonly IProgramTermRepository _terms;
    private readonly IUnitOfWork _uow;
    private readonly IClock _clock;
    private readonly IAuditService _audit;
    private readonly ICurrentUser _current;

    public ProgramTermService(IProgramTermRepository terms, IUnitOfWork uow, IClock clock, IAuditService audit, ICurrentUser current)
    {
        _terms = terms;
        _uow = uow;
        _clock = clock;
        _audit = audit;
        _current = current;
    }

    public async Task<IReadOnlyList<ProgramTermDto>> ListAsync(CancellationToken ct = default)
    {
        _current.RequireRole(UserRole.FacultyAdmin, UserRole.DepartmentHead, UserRole.Advisor, UserRole.Student);
        // Öğrenci yalnızca kayıtlı olduğu dönemleri görür.
        if (_current.Role == UserRole.Student)
            return (await _terms.ListForStudentAsync(_current.UserId, ct)).Select(ToDto).ToList();
        return (await _terms.ListAsync(ct)).Select(ToDto).ToList();
    }

    public async Task<ProgramTermDto> StartNewAsync(StartTermRequest request, CancellationToken ct = default)
    {
        _current.RequireRole(UserRole.FacultyAdmin);
        var name = Validate(request.Name, request.Year, request.StartDate, request.EndDate, request.DailyWage);

        if (await _terms.AnyAsync(t => t.Year == request.Year))
            throw new ConflictException($"{Label(request.Year)} dönemi zaten var. Her akademik yıl için tek dönem açılabilir.");

        var previous = await _terms.GetActiveAsync(ct);
        if (previous is not null && request.Year <= previous.Year)
            throw new DomainValidationException(nameof(request.Year), $"Yeni dönem, etkin dönemden ({Label(previous.Year)}) sonra gelmelidir.");

        await using var tx = await _uow.BeginTransactionAsync(ct);

        // Önce eski dönem kapatılır ve kaydedilir: "tek etkin dönem" kuralını veritabanı da denetler.
        if (previous is not null)
        {
            previous.IsActive = false;
            previous.ArchivedAt = _clock.UtcNow;
            await _terms.CloseOpenParticipationsAsync(previous.Id, request.StartDate.AddDays(-1),
                $"{Label(previous.Year)} program dönemi sona erdi.", ct);
            await _uow.SaveChangesAsync(ct);
        }

        var term = new ProgramTerm
        {
            Year = request.Year,
            Name = name,
            StartDate = request.StartDate,
            EndDate = request.EndDate,
            DailyWage = request.DailyWage ?? previous?.DailyWage ?? ProgramTerm.DefaultDailyWage,
            IsActive = true
        };
        await _terms.AddAsync(term);
        await _uow.SaveChangesAsync(ct);

        await _audit.RecordAsync(AuditActions.TermStarted, nameof(ProgramTerm), term.Id,
            previous is null ? $"{Label(term.Year)} dönemi başlatıldı." : $"{Label(term.Year)} dönemi başlatıldı; {Label(previous.Year)} dönemi arşive alındı.", ct: ct);
        await _uow.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return ToDto(term);
    }

    public async Task<ProgramTermDto> UpdateActiveAsync(UpdateTermRequest request, CancellationToken ct = default)
    {
        _current.RequireRole(UserRole.FacultyAdmin);
        var term = await _terms.GetActiveAsync(ct) ?? throw new NotFoundException("Etkin program dönemi yok.");
        term.Name = Validate(request.Name, term.Year, request.StartDate, request.EndDate, request.DailyWage);
        term.StartDate = request.StartDate;
        term.EndDate = request.EndDate;
        term.DailyWage = request.DailyWage ?? term.DailyWage;

        await _audit.RecordAsync(AuditActions.TermUpdated, nameof(ProgramTerm), term.Id,
            $"{Label(term.Year)} dönemi: {request.StartDate:dd.MM.yyyy} - {request.EndDate:dd.MM.yyyy}", ct: ct);
        await _uow.SaveChangesAsync(ct);
        return ToDto(term);
    }

    private static string Validate(string? name, int year, DateOnly start, DateOnly end, decimal? dailyWage)
    {
        var errors = new ValidationErrors();
        if (year is < 2000 or > 2100) errors.Add("Year", "Geçerli bir yıl giriniz.");
        if (start == default) errors.Add("StartDate", "Başlangıç tarihi zorunludur.");
        if (end == default) errors.Add("EndDate", "Bitiş tarihi zorunludur.");
        if (start != default && end != default && end <= start) errors.Add("EndDate", "Bitiş tarihi başlangıçtan sonra olmalıdır.");
        // Dönem bir akademik yıldır (ör. 2026-2027): {year} yılında başlar, en geç {year + 1} yılında biter.
        if (start != default && start.Year != year)
            errors.Add("StartDate", $"{Label(year)} dönemi {year} yılı içinde başlamalıdır.");
        if (end != default && end.Year != year && end.Year != year + 1)
            errors.Add("EndDate", $"{Label(year)} dönemi en geç {year + 1} yılı içinde bitmelidir.");
        if (dailyWage is <= 0 or > 100_000) errors.Add("DailyWage", "Günlük ücret 0'dan büyük olmalıdır.");
        errors.ThrowIfAny();

        var trimmed = InputNormalizer.Name(name ?? string.Empty);
        return trimmed.Length > 0 ? trimmed : $"{Label(year)} Dönemi";
    }

    /// <summary>Akademik yıl etiketi: 2026 → "2026-2027".</summary>
    public static string Label(int year) => $"{year}-{year + 1}";

    internal static ProgramTermDto ToDto(ProgramTerm t) => new()
    {
        Id = t.Id,
        Year = t.Year,
        Label = Label(t.Year),
        Name = t.Name,
        StartDate = t.StartDate,
        EndDate = t.EndDate,
        DailyWage = t.DailyWage,
        IsActive = t.IsActive,
        ArchivedAt = t.ArchivedAt
    };
}
