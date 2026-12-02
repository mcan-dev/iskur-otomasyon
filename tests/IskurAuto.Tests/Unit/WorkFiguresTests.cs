using IskurAuto.Core.Entities;
using IskurAuto.Core.Enums;
using IskurAuto.Service.Reports;
using Xunit;

namespace IskurAuto.Tests.Unit;

public class WorkFiguresTests
{
    private static readonly DateOnly Today = new(2026, 10, 21);

    private static MonthlyWorkPlan Plan(WorkPlanStatus status, params int[] days) => new()
    {
        Status = status,
        Days = days.Select(d => new WorkPlanDay { Date = new DateOnly(2026, 10, d) }).ToList()
    };

    private static HashSet<DateOnly> Dates(params int[] days) => days.Select(d => new DateOnly(2026, 10, d)).ToHashSet();

    [Fact]
    public void Hours_AreAttendedDaysTimesDailyHours()
    {
        var plan = Plan(WorkPlanStatus.Submitted, 6, 14, 20);

        var figures = WorkFigures.Compute(plan, Dates(6, 14), Array.Empty<LeaveRequest>(), Dates(), Today, dailyHours: 7.5m);

        Assert.Equal(2m, figures.AttendedDays);
        Assert.Equal(15m, figures.Hours);
        Assert.Equal(3m, figures.PlannedDays);
        Assert.Equal(1m, figures.MissingDays);
    }

    [Fact]
    public void ADraftPlan_CountsForNothing()
    {
        var figures = WorkFigures.Compute(Plan(WorkPlanStatus.Draft, 6), Dates(6), Array.Empty<LeaveRequest>(), Dates(), Today, 8);
        Assert.Equal(WorkFigures.Empty, figures);
    }

    [Theory]
    [InlineData(WorkPlanStatus.RevisionRequested)]
    [InlineData(WorkPlanStatus.Resubmitted)]
    public void APlanUnderRevision_OrResubmitted_StillCounts(WorkPlanStatus status)
    {
        var figures = WorkFigures.Compute(Plan(status, 6), Dates(6), Array.Empty<LeaveRequest>(), Dates(), Today, 8);
        Assert.Equal(1m, figures.AttendedDays);
    }

    [Fact]
    public void NoPlan_GivesEmptyFigures()
        => Assert.Equal(WorkFigures.Empty, WorkFigures.Compute(null, Dates(6), Array.Empty<LeaveRequest>(), Dates(), Today, 8));

    [Fact]
    public void AttendanceOnAnUnplannedDay_IsNotCountedAsWork()
    {
        var plan = Plan(WorkPlanStatus.Submitted, 6);

        var figures = WorkFigures.Compute(plan, Dates(7), Array.Empty<LeaveRequest>(), Dates(), Today, 8);

        Assert.Equal(0m, figures.Hours);
    }
}
