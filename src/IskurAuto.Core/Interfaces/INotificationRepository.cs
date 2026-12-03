using IskurAuto.Core.Entities;

namespace IskurAuto.Core.Interfaces;

public interface INotificationRepository : IRepository<Notification>
{
    Task<IReadOnlyList<Notification>> ListForUserAsync(int userId, bool unreadOnly, int take, CancellationToken ct = default);

    Task<int> CountUnreadAsync(int userId, CancellationToken ct = default);

    /// <summary>İzlenen halde, okunmamış bildirimler.</summary>
    Task<IReadOnlyList<Notification>> GetUnreadForUpdateAsync(int userId, CancellationToken ct = default);
}
