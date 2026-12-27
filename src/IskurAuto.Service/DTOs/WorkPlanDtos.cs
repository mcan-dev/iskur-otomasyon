using System.ComponentModel.DataAnnotations;
using IskurAuto.Core.Enums;

namespace IskurAuto.Service.DTOs;

public enum CalendarColor
{
    Green = 1,
    Red = 2,
    Yellow = 3,
    Gray = 4
}

public class WorkPlanDayInput
{
    public DateOnly Date { get; set; }

    [StringLength(500)]
    public string? Note { get; set; }
}

public class SaveWorkPlanRequest
{
    [Range(2000, 2100)]
    public int Year { get; set; }

    [Range(1, 12)]
    public int Month { get; set; }

    [StringLength(1000)]
    public string? StudentNote { get; set; }

    [Required]
    public List<WorkPlanDayInput> Days { get; set; } = new();

    /// <summary>Öğrenci: true ise plan gönderilir, false ise taslak olarak kaydedilir.</summary>
    public bool Submit { get; set; } = true;

    /// <summary>Fakülte sekreterinin düzeltme notu (gönderilmiş planı düzeltirken zorunlu, öğrenciye görünür).</summary>
    [StringLength(1000)]
    public string? CorrectionNote { get; set; }
}

/// <summary>Sekreterin öğrenciden plan düzenlemesi istemesi; not zorunludur.</summary>
public class RequestRevisionRequest
{
    [StringLength(1000)]
    public string? Note { get; set; }
}

public class WorkPlanRevisionDto
{
    public WorkPlanAction Action { get; set; }
    public string? Note { get; set; }
    public List<DateOnly> Days { get; set; } = new();
    public string? ByName { get; set; }
    public DateTime At { get; set; }
}

public class WorkPlanDayDto
{
    public DateOnly Date { get; set; }
    public bool IsLessonDay { get; set; }
    public string? Note { get; set; }
    public decimal Hours { get; set; }
}

public class WorkPlanDto
{
    public int Id { get; set; }
    public int StudentId { get; set; }
    public string StudentName { get; set; } = string.Empty;
    public string DepartmentName { get; set; } = string.Empty;
    public int Year { get; set; }
    public int Month { get; set; }
    public WorkPlanStatus Status { get; set; }
    public string? StudentNote { get; set; }
    public DateTime LastSavedAt { get; set; }
    public DateTime? SubmittedAt { get; set; }
    public string? ReviewedByName { get; set; }
    public DateTime? ReviewedAt { get; set; }
    public string? ReviewNote { get; set; }
    public int PlannedDays { get; set; }
    public decimal PlannedHours { get; set; }
    public List<WorkPlanDayDto> Days { get; set; } = new();

    /// <summary>Plan geçmişi (yeniden eskiye).</summary>
    public List<WorkPlanRevisionDto> Revisions { get; set; } = new();
}

public class WorkPlanSearchQuery
{
    [Range(2000, 2100)]
    public int Year { get; set; }

    [Range(1, 12)]
    public int Month { get; set; }

    public int? DepartmentId { get; set; }
    public int? AdvisorUserId { get; set; }
    public int? StudentId { get; set; }
    public WorkPlanStatus? Status { get; set; }
}

public class CalendarDayDto
{
    public DateOnly Date { get; set; }
    public CalendarColor Color { get; set; }
    public string Label { get; set; } = string.Empty;
    public bool IsSelectable { get; set; }
    public bool IsSelected { get; set; }
    public bool IsLessonDay { get; set; }
    public CourseSession? LessonSession { get; set; }
    public bool IsExamPeriod { get; set; }
    public string? Note { get; set; }
}

public class WorkPlanCalendarDto
{
    public int Year { get; set; }
    public int Month { get; set; }
    public WorkPlanStatus? PlanStatus { get; set; }

    /// <summary>Sekreterin düzenleme talebi ya da düzeltme notu.</summary>
    public string? ReviewNote { get; set; }
    public bool CanEdit { get; set; }
    public DateOnly EditDeadline { get; set; }

    /// <summary>Öğrenci bu dönemki ders programını kaydetti mi? Kaydetmeden çalışma günü seçemez.</summary>
    public bool CourseDaysSaved { get; set; }
    /// <summary>Çalışılan her günün saat karşılığı (ayardan gelir).</summary>
    public decimal DailyHours { get; set; }
    public int MinDaysPerWeek { get; set; }
    public int MaxDaysPerWeek { get; set; }
    public int MaxDaysPerMonth { get; set; }
    public List<CalendarDayDto> Days { get; set; } = new();
}

/// <summary>Üniversite hayatı boyunca çalışılabilecek toplam iş günü (varsayılan 140) ve kullanımı.</summary>
public class WorkLifetimeDto
{
    public int StudentId { get; set; }
    public int Limit { get; set; }

    /// <summary>Devam kaydı olan (çalışılmış) gün sayısı.</summary>
    public int WorkedDays { get; set; }

    /// <summary>Gönderilmiş planlarda bugünden sonraki çalışma günleri.</summary>
    public int UpcomingPlannedDays { get; set; }

    /// <summary>Limit − çalışılan gün.</summary>
    public int RemainingDays { get; set; }
}

public class CourseDayDto
{
    public DayOfWeek Day { get; set; }
    public CourseSession Session { get; set; } = CourseSession.FullDay;
}

public class CourseDaysRequest
{
    [Required]
    public List<CourseDayDto> Days { get; set; } = new();

    /// <summary>Hafta içi hiç dersi yok. Gün seçilmeden yanlışlıkla kaydedilmesin diye açıkça belirtilir.</summary>
    public bool NoCourses { get; set; }
}

public class HolidayDto
{
    public int Id { get; set; }
    public DateOnly Date { get; set; }
    public string Name { get; set; } = string.Empty;
}

public class HolidayRequest
{
    public DateOnly Date { get; set; }

    [Required, StringLength(150, MinimumLength = 2)]
    public string Name { get; set; } = string.Empty;
}

public class ExamPeriodDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
}

public class ExamPeriodRequest
{
    [Required, StringLength(150, MinimumLength = 2)]
    public string Name { get; set; } = string.Empty;

    public DateOnly StartDate { get; set; }

    public DateOnly EndDate { get; set; }
}
