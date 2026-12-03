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
/// Duyurular. Fakülte sekreteri yazar; kitle (herkes / öğrenciler / personel) ve isteğe bağlı bölüm ve
/// çalışma birimleri seçilir. Alıcılar yayım anında belirlenir, her birinin bildirim kutusuna düşer.
/// </summary>
public class AnnouncementService : IAnnouncementService
{
    private const int ListSize = 50;

    private readonly IAnnouncementRepository _announcements;
    private readonly IProgramTermRepository _terms;
    private readonly IDepartmentRepository _departments;
    private readonly IWorkUnitRepository _units;
    private readonly IUnitOfWork _uow;
    private readonly IClock _clock;
    private readonly IAuditService _audit;
    private readonly ICurrentUser _current;
    private readonly INotifier _notifier;

    public AnnouncementService(IAnnouncementRepository announcements, IProgramTermRepository terms, IDepartmentRepository departments,
        IWorkUnitRepository units, IUnitOfWork uow, IClock clock, IAuditService audit, ICurrentUser current, INotifier notifier)
    {
        _announcements = announcements;
        _terms = terms;
        _departments = departments;
        _units = units;
        _uow = uow;
        _clock = clock;
        _audit = audit;
        _current = current;
        _notifier = notifier;
    }

    public async Task<IReadOnlyList<AnnouncementDto>> ListAsync(CancellationToken ct = default)
    {
        _current.RequireRole(UserRole.FacultyAdmin);
        return (await _announcements.ListAsync(ListSize, ct)).Select(ToDto).ToList();
    }

    public async Task<IReadOnlyList<AnnouncementDto>> ListMineAsync(CancellationToken ct = default)
    {
        if (!_current.IsAuthenticated || _current.UserId == 0) throw new ForbiddenException("Oturum açmanız gerekir.");
        return (await _announcements.ListForUserAsync(_current.UserId, ListSize, ct)).Select(ToDto).ToList();
    }

    public async Task<AnnouncementDto> PublishAsync(CreateAnnouncementRequest request, CancellationToken ct = default)
    {
        _current.RequireRole(UserRole.FacultyAdmin);

        var errors = new ValidationErrors();
        var title = InputNormalizer.Name(request.Title ?? string.Empty);
        var body = (request.Body ?? string.Empty).Trim();
        if (title.Length == 0) errors.Add(nameof(request.Title), "Başlık zorunludur.");
        if (body.Length == 0) errors.Add(nameof(request.Body), "Duyuru metni zorunludur.");
        if (!Enum.IsDefined(request.Audience)) errors.Add(nameof(request.Audience), "Duyurunun kime gideceğini seçin.");

        var departmentIds = (request.DepartmentIds ?? new()).Distinct().ToList();
        var unitIds = (request.WorkUnitIds ?? new()).Distinct().ToList();
        var departments = new List<Department>();
        foreach (var id in departmentIds)
        {
            var d = await _departments.GetByIdAsync(id);
            if (d is null) errors.Add(nameof(request.DepartmentIds), "Seçilen bölüm bulunamadı.");
            else departments.Add(d);
        }
        var units = new List<WorkUnit>();
        foreach (var id in unitIds)
        {
            var u = await _units.GetByIdAsync(id);
            if (u is null) errors.Add(nameof(request.WorkUnitIds), "Seçilen çalışma birimi bulunamadı.");
            else units.Add(u);
        }
        errors.ThrowIfAny();

        var term = await _terms.GetActiveAsync(ct) ?? throw new ConflictException("Etkin program dönemi yok.");
        var recipients = (await _announcements.ResolveRecipientsAsync(request.Audience, departmentIds, unitIds, ct))
            .Where(id => id != _current.UserId).ToList();
        if (recipients.Count == 0)
            throw new DomainValidationException(nameof(request.Audience), "Seçilen kitlede duyurunun ulaşacağı kimse yok.");

        var announcement = new Announcement
        {
            ProgramTermId = term.Id,
            Title = title,
            Body = body,
            Audience = request.Audience,
            CreatedByUserId = _current.UserId,
            PublishedAt = _clock.UtcNow,
            RecipientCount = recipients.Count
        };
        foreach (var d in departments) announcement.Targets.Add(new AnnouncementTarget { DepartmentId = d.Id, Department = d });
        foreach (var u in units) announcement.Targets.Add(new AnnouncementTarget { WorkUnitId = u.Id, WorkUnit = u });
        foreach (var id in recipients) announcement.Recipients.Add(new AnnouncementRecipient { UserId = id });
        await _announcements.AddAsync(announcement);

        var message = body.Length > 300 ? body[..297] + "..." : body;
        foreach (var id in recipients)
            await _notifier.NotifyAsync(id, NotificationType.Announcement, $"Duyuru: {title}", message, "/duyurular");

        await _uow.SaveChangesAsync(ct);
        await _audit.RecordAsync(AuditActions.AnnouncementPublished, nameof(Announcement), announcement.Id,
            $"{TargetLabel(announcement)}: {recipients.Count} alıcı", ct: ct);
        await _uow.SaveChangesAsync(ct);

        return ToDto(announcement);
    }

    internal static string TargetLabel(Announcement a)
    {
        var who = a.Audience switch
        {
            AnnouncementAudience.Students => "öğrenciler",
            AnnouncementAudience.Staff => "personel",
            _ => "öğrenciler ve personel"
        };
        var places = a.Targets.Select(t => t.Department?.Name ?? t.WorkUnit?.Name).Where(n => !string.IsNullOrEmpty(n)).ToList();
        if (places.Count == 0)
            return a.Audience == AnnouncementAudience.Everyone ? "Herkes" : $"Tüm {who}";
        return $"{string.Join(", ", places)} · {who}";
    }

    private static AnnouncementDto ToDto(Announcement a) => new()
    {
        Id = a.Id,
        Title = a.Title,
        Body = a.Body,
        Audience = a.Audience,
        TargetLabel = TargetLabel(a),
        DepartmentIds = a.Targets.Where(t => t.DepartmentId != null).Select(t => t.DepartmentId!.Value).ToList(),
        WorkUnitIds = a.Targets.Where(t => t.WorkUnitId != null).Select(t => t.WorkUnitId!.Value).ToList(),
        CreatedByName = a.CreatedByUser?.FullName ?? string.Empty,
        PublishedAt = a.PublishedAt,
        RecipientCount = a.RecipientCount
    };
}
