using IskurAuto.Core.Entities;
using IskurAuto.Core.Enums;

namespace IskurAuto.Core.Interfaces;

public interface IAnnouncementRepository : IRepository<Announcement>
{
    /// <summary>Seçili dönemin duyuruları (hedefleri ve yayımlayanıyla), en yenisi önce.</summary>
    Task<IReadOnlyList<Announcement>> ListAsync(int take, CancellationToken ct = default);

    /// <summary>Kullanıcıya ulaşmış duyurular, en yenisi önce.</summary>
    Task<IReadOnlyList<Announcement>> ListForUserAsync(int userId, int take, CancellationToken ct = default);

    /// <summary>
    /// Alıcıları belirler: etkin öğrenciler (bölümü ya da güncel birimi seçilenlerden) ve aktif personel
    /// (bölümü seçilenlerden; birim seçildiyse o birimdeki öğrencilerin sorumlu personeli). Seçim yoksa bütün fakülte.
    /// </summary>
    Task<IReadOnlyList<int>> ResolveRecipientsAsync(AnnouncementAudience audience, IReadOnlyCollection<int> departmentIds,
        IReadOnlyCollection<int> workUnitIds, CancellationToken ct = default);
}
