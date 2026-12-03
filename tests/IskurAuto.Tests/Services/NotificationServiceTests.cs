using IskurAuto.Core.Entities;
using IskurAuto.Core.Enums;
using IskurAuto.Service.DTOs;
using IskurAuto.Tests.Support;
using Xunit;

namespace IskurAuto.Tests.Services;

/// <summary>Bildirim kutusu: izin sorumlu personele, plan düzenleme talebi öğrenciye bildirilir.</summary>
public class NotificationServiceTests
{
    private static void AddNovemberPlan(TestDb db, int studentId)
    {
        using var ctx = db.NewContext();
        var plan = new MonthlyWorkPlan { StudentProfileId = studentId, Year = 2026, Month = 11, Status = WorkPlanStatus.Submitted, LastSavedAt = db.Clock.UtcNow };
        foreach (var d in new[] { 3, 5, 10, 12 })
            plan.Days.Add(new WorkPlanDay { Date = new DateOnly(2026, 11, d) });
        ctx.WorkPlans.Add(plan);
        ctx.SaveChanges();
    }

    [Fact]
    public async Task LeaveTaken_IsSentToTheAdvisor_AndCanBeMarkedRead()
    {
        using var db = new TestDb();
        var seed = TestData.Seed(db);
        AddNovemberPlan(db, seed.MehmetId);

        db.Current.As(UserRole.Student, seed.MehmetUserId);
        using (var scope = db.NewScope())
            await scope.Leaves.RequestAsync(new CreateLeaveRequest { Days = [new DateOnly(2026, 11, 3)], Reason = LeaveReason.Health });

        db.Current.As(UserRole.Advisor, seed.AdvisorId, seed.BmId);
        using (var scope = db.NewScope())
        {
            var inbox = await scope.Notifications.GetMineAsync(unreadOnly: false);
            Assert.Equal(1, inbox.UnreadCount);
            var n = Assert.Single(inbox.Items);
            Assert.Equal(NotificationType.LeaveTaken, n.Type);
            Assert.Contains("Sağlık", n.Message);

            await scope.Notifications.MarkAllReadAsync();
        }

        using (var scope = db.NewScope())
            Assert.Equal(0, (await scope.Notifications.GetMineAsync(unreadOnly: false)).UnreadCount);
    }

    [Fact]
    public async Task LeaveOfStudentWithoutAdvisor_GoesToTheDepartmentHead()
    {
        using var db = new TestDb();
        var seed = TestData.Seed(db);
        using (var ctx = db.NewContext())
        {
            var elif = ctx.StudentProfiles.Single(s => s.Id == seed.ElifId);
            elif.DepartmentId = seed.BmId;   // BM'nin birim sorumlusu var; Elif'in sorumlu personeli yok
            ctx.SaveChanges();
        }
        AddNovemberPlan(db, seed.ElifId);

        db.Current.As(UserRole.Student, seed.ElifUserId);
        using (var scope = db.NewScope())
            await scope.Leaves.RequestAsync(new CreateLeaveRequest { Days = [new DateOnly(2026, 11, 5)], Reason = LeaveReason.Family });

        db.Current.As(UserRole.DepartmentHead, seed.HeadId, seed.BmId);
        using var head = db.NewScope();
        Assert.Single((await head.Notifications.GetMineAsync(unreadOnly: true)).Items);
    }

    [Fact]
    public async Task RevisionRequest_IsSentToTheStudent()
    {
        using var db = new TestDb();
        var seed = TestData.Seed(db);
        AddNovemberPlan(db, seed.MehmetId);
        int planId;
        using (var ctx = db.NewContext())
            planId = ctx.WorkPlans.Single().Id;

        db.Current.As(UserRole.FacultyAdmin, seed.AdminId);
        using (var scope = db.NewScope())
            await scope.WorkPlans.RequestRevisionAsync(planId, new RequestRevisionRequest { Note = "İkinci haftaya bir gün ekleyin" });

        db.Current.As(UserRole.Student, seed.MehmetUserId);
        using var student = db.NewScope();
        var n = Assert.Single((await student.Notifications.GetMineAsync(unreadOnly: true)).Items);
        Assert.Equal(NotificationType.PlanRevisionRequested, n.Type);
        Assert.Equal("/plan", n.Link);
        Assert.Contains("İkinci haftaya", n.Message);
    }
}
