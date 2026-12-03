using IskurAuto.Core.Enums;

namespace IskurAuto.Core.Entities;

/// <summary>
/// Fakülte sekreterinin yayımladığı duyuru. Kitle (herkes / öğrenciler / personel) ve isteğe bağlı olarak
/// bölüm ve çalışma birimi seçilir; alıcılar yayım anında belirlenip kaydedilir ve bildirim kutularına düşer.
/// Duyuru program dönemine aittir: geçmiş dönem seçildiğinde o dönemin duyuruları görüntülenir.
/// </summary>
public class Announcement : BaseEntity
{
    public int ProgramTermId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public AnnouncementAudience Audience { get; set; }
    public int CreatedByUserId { get; set; }

    /// <summary>Yayım zamanı (UTC).</summary>
    public DateTime PublishedAt { get; set; }

    public int RecipientCount { get; set; }

    public ProgramTerm ProgramTerm { get; set; } = null!;
    public User CreatedByUser { get; set; } = null!;
    public ICollection<AnnouncementTarget> Targets { get; set; } = new List<AnnouncementTarget>();
    public ICollection<AnnouncementRecipient> Recipients { get; set; } = new List<AnnouncementRecipient>();
}

/// <summary>Duyurunun hedeflendiği bölüm ya da çalışma birimi (ikisinden biri dolu).</summary>
public class AnnouncementTarget : BaseEntity
{
    public int AnnouncementId { get; set; }
    public int? DepartmentId { get; set; }
    public int? WorkUnitId { get; set; }

    public Announcement Announcement { get; set; } = null!;
    public Department? Department { get; set; }
    public WorkUnit? WorkUnit { get; set; }
}

/// <summary>Duyurunun yayım anında ulaştığı kullanıcı.</summary>
public class AnnouncementRecipient : BaseEntity
{
    public int AnnouncementId { get; set; }
    public int UserId { get; set; }

    public Announcement Announcement { get; set; } = null!;
    public User User { get; set; } = null!;
}
