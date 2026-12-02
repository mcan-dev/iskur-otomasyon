using IskurAuto.Core.Enums;

namespace IskurAuto.Core.Entities;

public class MonthlyWorkPlan : BaseEntity
{
    public int StudentProfileId { get; set; }

    public int Year { get; set; }

    public int Month { get; set; }

    public WorkPlanStatus Status { get; set; } = WorkPlanStatus.Draft;

    public string? StudentNote { get; set; }

    public DateTime LastSavedAt { get; set; }

    /// <summary>İlk gönderim zamanı.</summary>
    public DateTime? SubmittedAt { get; set; }

    /// <summary>Son düzenleme talebini ya da düzeltmeyi yapan fakülte sekreteri ve notu.</summary>
    public int? ReviewedByUserId { get; set; }

    public DateTime? ReviewedAt { get; set; }

    public string? ReviewNote { get; set; }

    public StudentProfile StudentProfile { get; set; } = null!;
    public User? ReviewedByUser { get; set; }
    public ICollection<WorkPlanDay> Days { get; set; } = new List<WorkPlanDay>();
    public ICollection<WorkPlanRevision> Revisions { get; set; } = new List<WorkPlanRevision>();
}
