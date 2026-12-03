namespace IskurAuto.Core.Entities;

/// <summary>
/// Öğrenciye özel izin hakkı değişikliği: önceki değer, yeni değer, gerekçe ve işlemi yapan kişi saklanır.
/// Değer boşsa öğrenci genel izin hakkını kullanır.
/// </summary>
public class LeaveAllowanceChange : BaseEntity
{
    public int StudentProfileId { get; set; }
    public int? OldDays { get; set; }
    public int? NewDays { get; set; }
    public string Reason { get; set; } = string.Empty;
    public int? ByUserId { get; set; }

    public StudentProfile StudentProfile { get; set; } = null!;
    public User? ByUser { get; set; }
}
