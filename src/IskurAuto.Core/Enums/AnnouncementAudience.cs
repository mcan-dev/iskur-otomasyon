namespace IskurAuto.Core.Enums;

/// <summary>Duyurunun gideceği kitle. Bölüm/birim seçilmezse bütün fakülte kapsanır.</summary>
public enum AnnouncementAudience
{
    /// <summary>Öğrenciler ve personel.</summary>
    Everyone = 1,
    Students = 2,
    Staff = 3
}
