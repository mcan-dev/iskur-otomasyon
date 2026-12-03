using IskurAuto.Core.Enums;

namespace IskurAuto.Core.Entities;

/// <summary>
/// Kişisel bildirim kutusu kaydı: izin kullanımı ve iadesi, plan düzenleme talebi ve düzeltmesi gibi olaylar
/// ilgili kişiye bildirilir. Bildirim, olayı üreten işlemle aynı kayıtta (aynı veritabanı işleminde) yazılır.
/// </summary>
public class Notification : BaseEntity
{
    public int RecipientUserId { get; set; }
    public NotificationType Type { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;

    /// <summary>Arayüzde açılacak sayfa (ör. /plan).</summary>
    public string? Link { get; set; }

    public DateTime? ReadAt { get; set; }

    public User RecipientUser { get; set; } = null!;
}
