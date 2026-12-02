using IskurAuto.Core.Entities;
using IskurAuto.Core.Enums;
using IskurAuto.Core.Exceptions;
using IskurAuto.Core.Interfaces;
using IskurAuto.Service.Abstractions;
using IskurAuto.Service.DTOs;
using IskurAuto.Service.Interfaces;

namespace IskurAuto.Service.Implementations;

/// <summary>
/// Bildirim kutusu. Diğer servisler <see cref="INotifier"/> ile bildirim ekler; bildirim, olayı üreten
/// işlemle aynı kaydetmede yazılır (işlem geri alınırsa bildirim de oluşmaz).
/// </summary>
public class NotificationService : INotificationService, INotifier
{
    private const int InboxSize = 30;

    private readonly INotificationRepository _notifications;
    private readonly IUserRepository _users;
    private readonly IUnitOfWork _uow;
    private readonly IClock _clock;
    private readonly ICurrentUser _current;

    public NotificationService(INotificationRepository notifications, IUserRepository users, IUnitOfWork uow, IClock clock, ICurrentUser current)
    {
        _notifications = notifications;
        _users = users;
        _uow = uow;
        _clock = clock;
        _current = current;
    }

    public async Task NotifyAsync(int recipientUserId, NotificationType type, string title, string message, string? link = null)
    {
        if (recipientUserId <= 0 || recipientUserId == _current.UserId) return;   // kişi kendi işlemi için bildirim almaz
        await _notifications.AddAsync(new Notification
        {
            RecipientUserId = recipientUserId,
            Type = type,
            Title = title,
            Message = message,
            Link = link
        });
    }

    public async Task NotifyStudentStaffAsync(StudentProfile student, NotificationType type, string title, string message, string? link = null)
    {
        // Sorumlu personel varsa ona, yoksa öğrencinin bölümündeki birim sorumlularına.
        var advisorId = student.CurrentAdvisorAssignment?.AdvisorUserId;
        if (advisorId is int id)
        {
            await NotifyAsync(id, type, title, message, link);
            return;
        }

        var heads = await _users.SearchAsync(new Core.Models.UserSearchCriteria
        {
            Role = UserRole.DepartmentHead, DepartmentId = student.DepartmentId, IsActive = true
        });
        foreach (var head in heads)
            await NotifyAsync(head.Id, type, title, message, link);
    }

    public async Task<NotificationInboxDto> GetMineAsync(bool unreadOnly, CancellationToken ct = default)
    {
        RequireUser();
        var items = await _notifications.ListForUserAsync(_current.UserId, unreadOnly, InboxSize, ct);
        return new NotificationInboxDto
        {
            UnreadCount = await _notifications.CountUnreadAsync(_current.UserId, ct),
            Items = items.Select(n => new NotificationDto
            {
                Id = n.Id,
                Type = n.Type,
                Title = n.Title,
                Message = n.Message,
                Link = n.Link,
                CreatedAt = n.CreatedAt,
                IsRead = n.ReadAt is not null
            }).ToList()
        };
    }

    public async Task MarkReadAsync(int id, CancellationToken ct = default)
    {
        RequireUser();
        var n = await _notifications.GetByIdAsync(id);
        if (n is null || n.RecipientUserId != _current.UserId)
            throw new NotFoundException("Bildirim bulunamadı.");
        n.ReadAt ??= _clock.UtcNow;
        await _uow.SaveChangesAsync(ct);
    }

    public async Task MarkAllReadAsync(CancellationToken ct = default)
    {
        RequireUser();
        foreach (var n in await _notifications.GetUnreadForUpdateAsync(_current.UserId, ct))
            n.ReadAt = _clock.UtcNow;
        await _uow.SaveChangesAsync(ct);
    }

    private void RequireUser()
    {
        if (!_current.IsAuthenticated || _current.UserId == 0)
            throw new ForbiddenException("Oturum açmanız gerekir.");
    }
}
