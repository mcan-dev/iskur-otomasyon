namespace IskurAuto.Core.Entities;

/// <summary>
/// Öğrenciye sorumlu personel öğretim elemanı atama kaydı. Birim Sorumlusu (veya Fakülte yönetimi) yapar.
/// Sorumlu personel değiştiğinde eski kayıt kapatılır, silinmez: "sorumlu personeli değiştiğinde geçmiş
/// sorumluluk kayıtları kaybolmamalıdır" (belge madde 9).
/// </summary>
public class AdvisorAssignment : BaseEntity
{
    public int StudentProfileId { get; set; }

    /// <summary>Sorumlu personel rolündeki kullanıcının Id'si.</summary>
    public int AdvisorUserId { get; set; }

    public DateOnly StartDate { get; set; }
    public DateOnly? EndDate { get; set; }

    public int AssignedByUserId { get; set; }

    public bool IsOpen => EndDate is null;

    public StudentProfile StudentProfile { get; set; } = null!;
    public User AdvisorUser { get; set; } = null!;
    public User AssignedByUser { get; set; } = null!;
}
