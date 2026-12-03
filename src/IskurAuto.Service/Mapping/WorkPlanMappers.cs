using IskurAuto.Core.Entities;
using IskurAuto.Core.Enums;
using IskurAuto.Core.Models;
using IskurAuto.Service.DTOs;
using IskurAuto.Service.WorkPlans;

namespace IskurAuto.Service.Mapping;

public static class WorkPlanMappers
{
    public static WorkPlanDto ToDto(this MonthlyWorkPlan plan, WorkPlanSettings settings)
    {
        var days = plan.Days.OrderBy(d => d.Date).ToList();

        return new WorkPlanDto
        {
            Id = plan.Id,
            StudentId = plan.StudentProfileId,
            StudentName = plan.StudentProfile.User.FullName,
            DepartmentName = plan.StudentProfile.Department.Name,
            Year = plan.Year,
            Month = plan.Month,
            Status = plan.Status,
            StudentNote = plan.StudentNote,
            LastSavedAt = plan.LastSavedAt,
            SubmittedAt = plan.SubmittedAt,
            ReviewedByName = plan.ReviewedByUser?.FullName,
            ReviewedAt = plan.ReviewedAt,
            ReviewNote = plan.ReviewNote,
            PlannedDays = days.Count,
            PlannedHours = days.Count * settings.DailyHours,
            Days = days.Select(d => new WorkPlanDayDto
            {
                Date = d.Date,
                IsLessonDay = d.IsLessonDay,
                Note = d.Note,
                Hours = settings.DailyHours
            }).ToList(),
            Revisions = plan.Revisions.OrderByDescending(r => r.CreatedAt).ThenByDescending(r => r.Id).Select(r => new WorkPlanRevisionDto
            {
                Action = r.Action,
                Note = r.Note,
                Days = r.Days.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(x => DateOnly.ParseExact(x, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture)).ToList(),
                ByName = r.ByUser?.FullName,
                At = r.CreatedAt
            }).ToList()
        };
    }

    public static HolidayDto ToDto(this Holiday h) => new() { Id = h.Id, Date = h.Date, Name = h.Name };

    public static ExamPeriodDto ToDto(this ExamPeriod e)
        => new() { Id = e.Id, Name = e.Name, StartDate = e.StartDate, EndDate = e.EndDate };

    /// <summary>
    /// Takvim renkleri: yarım gün dersli seçilen gün sarı, boş (dersi olmayan) seçilen gün yeşil.
    /// Aynı hafta içinde yarım gün dersli bir gün seçilip tamamen boş bir gün seçilmemişse o boş gün kırmızı yanar.
    /// Hafta sonu, tatil, program dışı ve tam gün dersli günler seçilemez.
    /// </summary>
    public static List<CalendarDayDto> ToCalendar(this PlanMonth month, MonthlyWorkPlan? plan)
    {
        var selected = plan?.Days.ToDictionary(d => d.Date) ?? new Dictionary<DateOnly, WorkPlanDay>();

        bool IsHalfDay(DateOnly d) => month.LessonSession(d) is CourseSession.Morning or CourseSession.Afternoon;
        bool IsFree(DateOnly d) => month.BlockOf(d) == DayBlock.None && month.LessonSession(d) is null;

        // Haftada yarım gün dersli bir gün seçildiyse, seçilmeyen boş günler kırmızı gösterilir.
        var weeksWithHalfDaySelected = selected.Keys
            .Where(IsHalfDay)
            .Select(PlanMonth.WeekStart)
            .ToHashSet();

        return month.Days.Select(date =>
        {
            selected.TryGetValue(date, out var chosen);
            var block = month.BlockOf(date);
            var lesson = month.IsLessonDay(date);

            var (color, label) = block switch
            {
                DayBlock.Weekend => (CalendarColor.Red, "Hafta sonu"),
                DayBlock.Holiday => (CalendarColor.Red, "Resmî tatil"),
                DayBlock.OutsideProgram => (CalendarColor.Red, "Program dışı"),
                DayBlock.FullDayLesson => (CalendarColor.Red, "Tam gün ders, seçilemez"),
                _ when chosen is not null && IsHalfDay(date) => (CalendarColor.Yellow, "Seçildi, yarım gün dersli gün"),
                _ when chosen is not null => (CalendarColor.Green, "Seçildi, boş gün"),
                _ when IsFree(date) && weeksWithHalfDaySelected.Contains(PlanMonth.WeekStart(date))
                    => (CalendarColor.Red, "Boş gün seçilmedi; bu hafta yarım gün dersli gün seçildi"),
                _ when lesson => (CalendarColor.Gray, "Yarım gün dersli gün"),
                _ => (CalendarColor.Gray, "Boş gün, henüz seçilmedi")
            };

            return new CalendarDayDto
            {
                Date = date,
                Color = color,
                Label = label,
                IsSelectable = block == DayBlock.None,
                IsSelected = chosen is not null,
                IsLessonDay = lesson,
                LessonSession = month.LessonSession(date),
                IsExamPeriod = month.IsExamDay(date),
                Note = chosen?.Note
            };
        }).ToList();
    }
}
