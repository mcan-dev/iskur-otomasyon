using IskurAuto.Core.Enums;

namespace IskurAuto.Core.Entities;

/// <summary>
/// Plan geçmişi: her kaydetme, gönderme, düzenleme talebi ve sekreter düzeltmesi o anki gün listesiyle
/// birlikte saklanır (önceki sürüm, tarih ve işlemi yapan kişi).
/// </summary>
public class WorkPlanRevision : BaseEntity
{
    public int MonthlyWorkPlanId { get; set; }

    public WorkPlanAction Action { get; set; }

    public string? Note { get; set; }

    /// <summary>O andaki plan günleri, virgülle ayrılmış yyyy-MM-dd.</summary>
    public string Days { get; set; } = string.Empty;

    public int DayCount { get; set; }

    public int? ByUserId { get; set; }

    public MonthlyWorkPlan MonthlyWorkPlan { get; set; } = null!;
    public User? ByUser { get; set; }
}
