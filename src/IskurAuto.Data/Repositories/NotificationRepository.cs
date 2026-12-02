using IskurAuto.Core.Entities;
using IskurAuto.Core.Interfaces;
using IskurAuto.Data.Context;
using Microsoft.EntityFrameworkCore;

namespace IskurAuto.Data.Repositories;

public class NotificationRepository : GenericRepository<Notification>, INotificationRepository
{
    public NotificationRepository(IskurAutoDbContext context) : base(context) { }

    public async Task<IReadOnlyList<Notification>> ListForUserAsync(int userId, bool unreadOnly, int take, CancellationToken ct = default)
        => await Context.Notifications.AsNoTracking()
            .Where(n => n.RecipientUserId == userId && (!unreadOnly || n.ReadAt == null))
            .OrderByDescending(n => n.CreatedAt).ThenByDescending(n => n.Id)
            .Take(take)
            .ToListAsync(ct);

    public Task<int> CountUnreadAsync(int userId, CancellationToken ct = default)
        => Context.Notifications.CountAsync(n => n.RecipientUserId == userId && n.ReadAt == null, ct);

    public async Task<IReadOnlyList<Notification>> GetUnreadForUpdateAsync(int userId, CancellationToken ct = default)
        => await Context.Notifications.Where(n => n.RecipientUserId == userId && n.ReadAt == null).ToListAsync(ct);
}
