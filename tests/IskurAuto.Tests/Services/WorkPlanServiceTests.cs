using IskurAuto.Core.Constants;
using IskurAuto.Core.Entities;
using IskurAuto.Core.Enums;
using IskurAuto.Core.Exceptions;
using IskurAuto.Service.DTOs;
using IskurAuto.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace IskurAuto.Tests.Services;

public class WorkPlanServiceTests
{
    // Testlerde saat 21 Ekim 2026. Kasım planı 1 Ekim'de açılır, 5 Kasım'da kapanır.
    private static SaveWorkPlanRequest NovemberPlan(params int[] days) => new()
    {
        Year = 2026,
        Month = 11,
        Days = days.Select(d => new WorkPlanDayInput { Date = new DateOnly(2026, 11, d) }).ToList()
    };

    private static SaveWorkPlanRequest ValidPlan() => NovemberPlan(3, 10, 17, 24);

    private static (TestDb Db, SeedResult Seed) StudentSession()
    {
        var db = new TestDb();
        var seed = TestData.Seed(db);
        db.Current.As(UserRole.Student, seed.MehmetUserId);
        return (db, seed);
    }

    [Fact]
    public async Task SaveMyPlan_WithValidDays_SubmitsPlanWithHours()
    {
        var (db, _) = StudentSession();
        using var _ = db;
        using var scope = db.NewScope();

        var plan = await scope.WorkPlans.SaveMyPlanAsync(ValidPlan());

        Assert.Equal(WorkPlanStatus.Submitted, plan.Status);
        Assert.NotNull(plan.SubmittedAt);
        Assert.Equal(4, plan.PlannedDays);
        Assert.Equal(30m, plan.PlannedHours);
    }

    [Fact]
    public async Task SaveMyPlan_EveryPlannedDayIsASevenAndAHalfHourDay()
    {
        var (db, _) = StudentSession();
        using var _ = db;
        using var scope = db.NewScope();

        var plan = await scope.WorkPlans.SaveMyPlanAsync(ValidPlan());

        Assert.All(plan.Days, d => Assert.Equal(7.5m, d.Hours));
        Assert.Equal(plan.PlannedDays * 7.5m, plan.PlannedHours);
    }

    [Fact]
    public async Task SaveMyPlan_AfterSubmission_IsRejectedAndKeepsOriginalDays()
    {
        var (db, _) = StudentSession();
        using var _ = db;

        using (var scope = db.NewScope())
            await scope.WorkPlans.SaveMyPlanAsync(ValidPlan());
        using (var scope = db.NewScope())
            await Assert.ThrowsAsync<ConflictException>(() => scope.WorkPlans.SaveMyPlanAsync(NovemberPlan(4, 10, 17, 24)));

        using var verify = db.NewContext();
        var plan = await verify.WorkPlans.Include(p => p.Days).SingleAsync();
        Assert.Equal(WorkPlanStatus.Submitted, plan.Status);
        Assert.Contains(plan.Days, d => d.Date == new DateOnly(2026, 11, 3));
        Assert.DoesNotContain(plan.Days, d => d.Date == new DateOnly(2026, 11, 4));
    }

    [Fact]
    public async Task SaveMyPlan_WithRuleViolations_ThrowsValidationAndStoresNothing()
    {
        var (db, _) = StudentSession();
        using var _ = db;

        using (var scope = db.NewScope())
        {
            var ex = await Assert.ThrowsAsync<DomainValidationException>(() =>
                scope.WorkPlans.SaveMyPlanAsync(NovemberPlan(3, 10, 17)));
            Assert.True(ex.Errors.ContainsKey("Days"));
        }

        using var verify = db.NewContext();
        Assert.False(await verify.WorkPlans.AnyAsync());
    }

    [Fact]
    public async Task SaveMyPlan_HalfDayLessonDayNeedsNoExplanation()
    {
        var (db, _) = StudentSession();
        using var _ = db;

        using (var scope = db.NewScope())
            await scope.CourseDays.SetMineAsync(new CourseDaysRequest { Days = [new CourseDayDto { Day = DayOfWeek.Tuesday, Session = CourseSession.Morning }] });

        using (var scope = db.NewScope())
        {
            var plan = await scope.WorkPlans.SaveMyPlanAsync(ValidPlan());
            Assert.All(plan.Days, d => Assert.True(d.IsLessonDay));
        }
    }

    [Fact]
    public async Task SaveMyPlan_FullDayLessonDay_CannotBeAWorkDay()
    {
        var (db, _) = StudentSession();
        using var _ = db;

        using (var scope = db.NewScope())
            await scope.CourseDays.SetMineAsync(new CourseDaysRequest { Days = [new CourseDayDto { Day = DayOfWeek.Tuesday, Session = CourseSession.FullDay }] });

        using (var scope = db.NewScope())
        {
            var ex = await Assert.ThrowsAsync<DomainValidationException>(() => scope.WorkPlans.SaveMyPlanAsync(ValidPlan()));
            Assert.Contains("tam gün dersiniz", string.Join(" ", ex.Errors["Days"]));
        }
    }

    [Fact]
    public async Task SaveMyPlan_HolidayIsRejected()
    {
        var (db, seed) = StudentSession();
        using var _ = db;
        db.Current.As(UserRole.FacultyAdmin, seed.AdminId);
        using (var scope = db.NewScope())
            await scope.Calendar.AddHolidayAsync(new HolidayRequest { Date = new DateOnly(2026, 11, 10), Name = "Deneme tatili" });

        db.Current.As(UserRole.Student, seed.MehmetUserId);
        using (var scope = db.NewScope())
            await Assert.ThrowsAsync<DomainValidationException>(() => scope.WorkPlans.SaveMyPlanAsync(ValidPlan()));
    }

    [Fact]
    public async Task SaveMyPlan_BeforeWindowOpens_IsRejected()
    {
        var (db, _) = StudentSession();
        using var _ = db;
        var request = new SaveWorkPlanRequest
        {
            Year = 2026,
            Month = 12,
            Days = new[] { 3, 10, 17 }.Select(d => new WorkPlanDayInput { Date = new DateOnly(2026, 12, d) }).ToList()
        };
        using var scope = db.NewScope();

        await Assert.ThrowsAsync<ConflictException>(() => scope.WorkPlans.SaveMyPlanAsync(request));
    }

    [Fact]
    public async Task SaveMyPlan_AfterDeadline_IsRejected()
    {
        var (db, _) = StudentSession();
        using var _ = db;
        db.Clock.AdvanceDays(17);   // 7 Kasım
        using var scope = db.NewScope();

        await Assert.ThrowsAsync<ConflictException>(() => scope.WorkPlans.SaveMyPlanAsync(ValidPlan()));
    }

    [Fact]
    public async Task SaveMyPlan_ForPassiveStudent_IsRejected()
    {
        var (db, seed) = StudentSession();
        using var _ = db;
        db.Current.As(UserRole.FacultyAdmin, seed.AdminId);
        using (var scope = db.NewScope())
            await scope.Students.EndParticipationAsync(seed.MehmetId, new EndParticipationRequest { Reason = "Ayrıldı" });

        db.Current.As(UserRole.Student, seed.MehmetUserId);
        using (var scope = db.NewScope())
            await Assert.ThrowsAsync<ConflictException>(() => scope.WorkPlans.SaveMyPlanAsync(ValidPlan()));
    }

    [Fact]
    public async Task SaveMyPlan_AsDraft_CanBeChangedAndSubmittedLater_AndDraftIsNotEffective()
    {
        var (db, seed) = StudentSession();
        using var _ = db;

        using (var scope = db.NewScope())
        {
            var draft = ValidPlan();
            draft.Submit = false;
            var saved = await scope.WorkPlans.SaveMyPlanAsync(draft);
            Assert.Equal(WorkPlanStatus.Draft, saved.Status);
            Assert.Null(saved.SubmittedAt);
        }

        using (var scope = db.NewScope())
        {
            var submitted = await scope.WorkPlans.SaveMyPlanAsync(NovemberPlan(4, 10, 17, 24));
            Assert.Equal(WorkPlanStatus.Submitted, submitted.Status);
            Assert.Equal(new[] { WorkPlanAction.Submitted, WorkPlanAction.DraftSaved }, submitted.Revisions.Select(r => r.Action));
        }
    }

    [Fact]
    public async Task RevisionRequest_RequiresNote_StudentResubmitsEvenAfterDeadline()
    {
        var (db, seed) = StudentSession();
        using var _ = db;

        WorkPlanDto plan;
        using (var scope = db.NewScope())
            plan = await scope.WorkPlans.SaveMyPlanAsync(ValidPlan());

        db.Clock.AdvanceDays(12);   // 2 Kasım: ay başladı, plan geçerli; reddedilmez, düzenleme istenir
        db.Current.As(UserRole.FacultyAdmin, seed.AdminId);
        using (var scope = db.NewScope())
        {
            await Assert.ThrowsAsync<DomainValidationException>(() =>
                scope.WorkPlans.RequestRevisionAsync(plan.Id, new RequestRevisionRequest { Note = " " }));

            var requested = await scope.WorkPlans.RequestRevisionAsync(plan.Id, new RequestRevisionRequest { Note = "Üçüncü hafta değişmeli" });
            Assert.Equal(WorkPlanStatus.RevisionRequested, requested.Status);
            Assert.Equal("Üçüncü hafta değişmeli", requested.ReviewNote);
            Assert.Equal("Ayşe Kaya", requested.ReviewedByName);

            await Assert.ThrowsAsync<ConflictException>(() =>
                scope.WorkPlans.RequestRevisionAsync(plan.Id, new RequestRevisionRequest { Note = "Tekrar" }));
        }

        db.Clock.AdvanceDays(5);   // düzenleme süresi geçti, ama düzenleme istenen plan yeniden gönderilebilir
        db.Current.As(UserRole.Student, seed.MehmetUserId);
        using (var scope = db.NewScope())
        {
            var calendar = await scope.WorkPlans.GetMyCalendarAsync(2026, 11);
            Assert.True(calendar.CanEdit);
            Assert.Equal("Üçüncü hafta değişmeli", calendar.ReviewNote);

            var draft = NovemberPlan(4, 10, 17, 24);
            draft.Submit = false;
            await Assert.ThrowsAsync<ConflictException>(() => scope.WorkPlans.SaveMyPlanAsync(draft));

            var resubmitted = await scope.WorkPlans.SaveMyPlanAsync(NovemberPlan(4, 10, 17, 24));
            Assert.Equal(WorkPlanStatus.Resubmitted, resubmitted.Status);
        }
    }

    [Fact]
    public async Task FutureMonthPlan_IsValidUnlessRejected_AndRejectedPlanCountsOnlyAfterResubmission()
    {
        var (db, seed) = StudentSession();
        using var _ = db;

        WorkPlanDto plan;
        using (var scope = db.NewScope())
            plan = await scope.WorkPlans.SaveMyPlanAsync(ValidPlan());
        Assert.True(plan.Status.IsEffective());   // onay beklemez; reddedilmezse ayı gelince geçerlidir
        using (var scope = db.NewScope())
            await scope.Leaves.RequestAsync(new CreateLeaveRequest { Days = [new DateOnly(2026, 11, 3)], Reason = LeaveReason.Health });

        db.Current.As(UserRole.FacultyAdmin, seed.AdminId);
        using (var scope = db.NewScope())
        {
            var rejected = await scope.WorkPlans.RequestRevisionAsync(plan.Id, new RequestRevisionRequest { Note = "Günleri değiştirin" });
            Assert.Equal(WorkPlanStatus.Rejected, rejected.Status);
            Assert.False(rejected.Status.IsEffective());
            Assert.Equal(WorkPlanAction.Rejected, rejected.Revisions[0].Action);
            await Assert.ThrowsAsync<ConflictException>(() =>
                scope.WorkPlans.RequestRevisionAsync(plan.Id, new RequestRevisionRequest { Note = "Tekrar" }));
        }
        using (var ctx = db.NewContext())
            Assert.Equal(LeaveStatus.Cancelled, (await ctx.LeaveRequests.SingleAsync()).Status);

        db.Current.As(UserRole.Student, seed.MehmetUserId);
        using (var scope = db.NewScope())
        {
            Assert.Equal(0, (await scope.WorkPlans.GetMyLifetimeAsync()).UpcomingPlannedDays);
            Assert.True((await scope.WorkPlans.GetMyCalendarAsync(2026, 11)).CanEdit);
            var draft = NovemberPlan(4, 10, 17, 24);
            draft.Submit = false;
            await Assert.ThrowsAsync<ConflictException>(() => scope.WorkPlans.SaveMyPlanAsync(draft));
            Assert.Equal(WorkPlanStatus.Resubmitted, (await scope.WorkPlans.SaveMyPlanAsync(NovemberPlan(4, 10, 17, 24))).Status);
            Assert.Equal(4, (await scope.WorkPlans.GetMyLifetimeAsync()).UpcomingPlannedDays);
        }
    }

    [Fact]
    public async Task Correction_BySecretary_NeedsNoteForSubmittedPlan_AndRefundsLeavesOnRemovedDays()
    {
        var (db, seed) = StudentSession();
        using var _ = db;

        using (var scope = db.NewScope())
            await scope.WorkPlans.SaveMyPlanAsync(ValidPlan());
        using (var scope = db.NewScope())
            await scope.Leaves.RequestAsync(new CreateLeaveRequest { Days = [new DateOnly(2026, 11, 3)], Reason = LeaveReason.Health });

        db.Current.As(UserRole.FacultyAdmin, seed.AdminId);
        using (var scope = db.NewScope())
        {
            await Assert.ThrowsAsync<DomainValidationException>(() =>
                scope.WorkPlans.SaveForStudentAsync(seed.MehmetId, NovemberPlan(4, 10, 17, 24)));

            var request = NovemberPlan(4, 10, 17, 24);
            request.CorrectionNote = "3 Kasım yerine 4 Kasım";
            var corrected = await scope.WorkPlans.SaveForStudentAsync(seed.MehmetId, request);
            Assert.Equal(WorkPlanStatus.Submitted, corrected.Status);
            Assert.Equal("3 Kasım yerine 4 Kasım", corrected.ReviewNote);
            Assert.Equal(WorkPlanAction.Corrected, corrected.Revisions[0].Action);
            Assert.DoesNotContain(corrected.Days, d => d.Date == new DateOnly(2026, 11, 3));
        }

        using var verify = db.NewContext();
        var leave = await verify.LeaveRequests.SingleAsync();
        Assert.Equal(LeaveStatus.Cancelled, leave.Status);
    }

    [Fact]
    public async Task RevisionRequest_AndCorrection_AreOnlyForFacultyAdmin()
    {
        var (db, seed) = StudentSession();
        using var _ = db;

        WorkPlanDto plan;
        using (var scope = db.NewScope())
            plan = await scope.WorkPlans.SaveMyPlanAsync(ValidPlan());

        db.Current.As(UserRole.DepartmentHead, seed.HeadId, seed.BmId);
        using (var scope = db.NewScope())
        {
            await Assert.ThrowsAsync<ForbiddenException>(() =>
                scope.WorkPlans.RequestRevisionAsync(plan.Id, new RequestRevisionRequest { Note = "x" }));
            await Assert.ThrowsAsync<ForbiddenException>(() =>
                scope.WorkPlans.SaveForStudentAsync(seed.MehmetId, NovemberPlan(4, 10, 17, 24)));
        }
    }

    [Fact]
    public async Task Calendar_ShowsSelectedAndLockedState()
    {
        var (db, _) = StudentSession();
        using var _ = db;

        using (var scope = db.NewScope())
            await scope.WorkPlans.SaveMyPlanAsync(ValidPlan());

        using (var scope = db.NewScope())
        {
            var calendar = await scope.WorkPlans.GetMyCalendarAsync(2026, 11);
            Assert.False(calendar.CanEdit);   // gönderildi; değişiklik için sekreter düzenleme ister
            Assert.Equal(new DateOnly(2026, 11, 5), calendar.EditDeadline);
            Assert.Equal(1, calendar.MinDaysPerWeek);
            Assert.Equal(3, calendar.MaxDaysPerWeek);
            Assert.Equal(14, calendar.MaxDaysPerMonth);
            Assert.Equal(WorkPlanStatus.Submitted, calendar.PlanStatus);
            Assert.Equal(30, calendar.Days.Count);
            Assert.Equal(CalendarColor.Green, calendar.Days.Single(d => d.Date == new DateOnly(2026, 11, 3)).Color);
            Assert.Equal(CalendarColor.Red, calendar.Days.Single(d => d.Date == new DateOnly(2026, 11, 1)).Color);
        }
    }

    [Fact]
    public async Task History_KeepsPreviousMonthsAndIsolatesStudents()
    {
        var (db, seed) = StudentSession();
        using var _ = db;

        using (var scope = db.NewScope())
            await scope.WorkPlans.SaveMyPlanAsync(ValidPlan());

        db.Clock.AdvanceDays(40);   // 30 Kasım
        using (var scope = db.NewScope())
            await Assert.ThrowsAsync<NotFoundException>(() => scope.WorkPlans.GetMyPlanAsync(2026, 12));

        using (var scope = db.NewScope())
        {
            var history = await scope.WorkPlans.ListMyPlansAsync();
            Assert.Single(history);
        }

        db.Current.As(UserRole.Student, seed.ElifUserId);
        using (var scope = db.NewScope())
            Assert.Empty(await scope.WorkPlans.ListMyPlansAsync());
    }

    [Fact]
    public async Task Visibility_FollowsRoleScope()
    {
        var (db, seed) = StudentSession();
        using var _ = db;

        WorkPlanDto plan;
        using (var scope = db.NewScope())
            plan = await scope.WorkPlans.SaveMyPlanAsync(ValidPlan());
        var query = new WorkPlanSearchQuery { Year = 2026, Month = 11 };

        db.Current.As(UserRole.FacultyAdmin, seed.AdminId);
        using (var scope = db.NewScope())
            Assert.Single(await scope.WorkPlans.SearchAsync(query));

        db.Current.As(UserRole.DepartmentHead, seed.HeadId, seed.BmId);
        using (var scope = db.NewScope())
            Assert.Single(await scope.WorkPlans.SearchAsync(query));

        db.Current.As(UserRole.Advisor, seed.AdvisorId, seed.BmId);
        using (var scope = db.NewScope())
        {
            Assert.Single(await scope.WorkPlans.SearchAsync(query));
            await scope.WorkPlans.GetByIdAsync(plan.Id);
        }

        db.Current.As(UserRole.Advisor, seed.AdvisorYmId, seed.YmId);
        using (var scope = db.NewScope())
        {
            Assert.Empty(await scope.WorkPlans.SearchAsync(query));
            await Assert.ThrowsAsync<NotFoundException>(() => scope.WorkPlans.GetByIdAsync(plan.Id));
        }

        db.Current.As(UserRole.Student, seed.ElifUserId);
        using (var scope = db.NewScope())
        {
            await Assert.ThrowsAsync<NotFoundException>(() => scope.WorkPlans.GetByIdAsync(plan.Id));
            await Assert.ThrowsAsync<ForbiddenException>(() => scope.WorkPlans.SearchAsync(query));
        }
    }

    [Fact]
    public async Task SaveForStudent_IsOnlyForFacultyAdmin()
    {
        var (db, seed) = StudentSession();
        using var _ = db;
        db.Current.As(UserRole.DepartmentHead, seed.HeadId, seed.BmId);
        using var scope = db.NewScope();

        await Assert.ThrowsAsync<ForbiddenException>(() => scope.WorkPlans.SaveForStudentAsync(seed.MehmetId, ValidPlan()));
    }

    [Fact]
    public async Task Saving_WritesAuditRecordWithoutPersonalData()
    {
        var (db, _) = StudentSession();
        using var _ = db;

        using (var scope = db.NewScope())
            await scope.WorkPlans.SaveMyPlanAsync(ValidPlan());

        using var verify = db.NewContext();
        var log = await verify.AuditLogs.SingleAsync(a => a.Action == AuditActions.WorkPlanSubmitted);
        Assert.Equal("Kasım 2026 planı gönderildi, 4 gün seçildi", log.Details);
    }
}

public class CourseDayAndCalendarServiceTests
{
    [Fact]
    public async Task CourseDays_AreStoredWithoutDuplicates_AndWeekendIsRejected()
    {
        using var db = new TestDb();
        var seed = TestData.Seed(db);
        db.Current.As(UserRole.Student, seed.MehmetUserId);

        using (var scope = db.NewScope())
        {
            var saved = await scope.CourseDays.SetMineAsync(new CourseDaysRequest
            {
                Days =
                [
                    new CourseDayDto { Day = DayOfWeek.Wednesday, Session = CourseSession.Morning },
                    new CourseDayDto { Day = DayOfWeek.Monday },
                    new CourseDayDto { Day = DayOfWeek.Monday }
                ]
            });
            Assert.Equal(new[] { DayOfWeek.Monday, DayOfWeek.Wednesday }, saved.Select(c => c.Day));
            await Assert.ThrowsAsync<DomainValidationException>(() =>
                scope.CourseDays.SetMineAsync(new CourseDaysRequest { Days = [new CourseDayDto { Day = DayOfWeek.Saturday }] }));
        }

        using (var scope = db.NewScope())
        {
            await scope.CourseDays.SetMineAsync(new CourseDaysRequest
            {
                Days =
                [
                    new CourseDayDto { Day = DayOfWeek.Wednesday, Session = CourseSession.Afternoon },
                    new CourseDayDto { Day = DayOfWeek.Friday }
                ]
            });
            var stored = await scope.CourseDays.GetMineAsync();
            Assert.Equal(new[] { DayOfWeek.Wednesday, DayOfWeek.Friday }, stored.Select(c => c.Day));
            Assert.Equal(CourseSession.Afternoon, stored[0].Session);   // öğleden sonra seçimi korunur
            Assert.Equal(CourseSession.FullDay, stored[1].Session);
        }
    }

    [Fact]
    public async Task Plan_NeedsTheCourseProgramOnce_ThenNeverAgainInTheTerm()
    {
        using var db = new TestDb();
        var seed = TestData.Seed(db);
        db.Current.As(UserRole.Student, seed.MehmetUserId);
        using (var ctx = db.NewContext())
        {
            ctx.StudentCourseDays.RemoveRange(ctx.StudentCourseDays.Where(c => c.StudentProfileId == seed.MehmetId));
            await ctx.SaveChangesAsync();
        }
        SaveWorkPlanRequest Plan(int month, bool submit, params int[] days) => new()
        {
            Year = 2026, Month = month, Submit = submit,
            Days = days.Select(d => new WorkPlanDayInput { Date = new DateOnly(2026, month, d) }).ToList()
        };

        using (var scope = db.NewScope())
        {
            Assert.False((await scope.WorkPlans.GetMyCalendarAsync(2026, 11)).CourseDaysSaved);
            // Ders programı kaydedilmeden taslak bile kaydedilemez.
            foreach (var submit in new[] { false, true })
            {
                var error = await Assert.ThrowsAsync<DomainValidationException>(() => scope.WorkPlans.SaveMyPlanAsync(Plan(11, submit, 3, 10, 17, 24)));
                Assert.True(error.Errors.ContainsKey("CourseDays"));
            }
        }

        // Her öğrencinin dersi vardır: gün işaretlemeden kaydedilemez.
        using (var scope = db.NewScope())
        {
            await Assert.ThrowsAsync<DomainValidationException>(() => scope.CourseDays.SetMineAsync(new CourseDaysRequest()));
            Assert.Single(await scope.CourseDays.SetMineAsync(new CourseDaysRequest { Days = [new CourseDayDto { Day = DayOfWeek.Friday, Session = CourseSession.Morning }] }));
            await Assert.ThrowsAsync<DomainValidationException>(() => scope.CourseDays.SetMineAsync(new CourseDaysRequest()));   // sonradan boşaltılamaz
        }

        using (var scope = db.NewScope())
            await scope.WorkPlans.SaveMyPlanAsync(Plan(11, true, 3, 10, 17, 24));

        // Sonraki ay yeniden kaydetmek gerekmez.
        db.Clock.AdvanceDays(20);
        using (var scope = db.NewScope())
        {
            Assert.True((await scope.WorkPlans.GetMyCalendarAsync(2026, 12)).CourseDaysSaved);
            Assert.Equal(5, (await scope.WorkPlans.SaveMyPlanAsync(Plan(12, true, 1, 8, 15, 22, 29))).PlannedDays);
        }
    }

    [Fact]
    public async Task CourseDaysAndPlan_CannotBeSaved_WithoutIban()
    {
        using var db = new TestDb();
        var seed = TestData.Seed(db);
        db.Current.As(UserRole.Student, seed.MehmetUserId);

        using (var ctx = db.NewContext())
        {
            (await ctx.StudentProfiles.FindAsync(seed.MehmetId))!.Iban = string.Empty;
            await ctx.SaveChangesAsync();
        }

        using var scope = db.NewScope();
        var days = new CourseDaysRequest { Days = [new CourseDayDto { Day = DayOfWeek.Monday }] };

        var courseError = await Assert.ThrowsAsync<DomainValidationException>(() => scope.CourseDays.SetMineAsync(days));
        Assert.True(courseError.Errors.ContainsKey("Iban"));

        var planError = await Assert.ThrowsAsync<DomainValidationException>(() =>
            scope.WorkPlans.SaveMyPlanAsync(new SaveWorkPlanRequest { Year = 2026, Month = 11, Days = new() }));
        Assert.True(planError.Errors.ContainsKey("Iban"));
    }

    [Fact]
    public async Task Holidays_AreAdminOnly_UniquePerDate_AndVisibleToEveryone()
    {
        using var db = new TestDb();
        var seed = TestData.Seed(db);
        var request = new HolidayRequest { Date = new DateOnly(2026, 10, 29), Name = "Cumhuriyet Bayramı" };

        db.Current.As(UserRole.DepartmentHead, seed.HeadId, seed.BmId);
        using (var scope = db.NewScope())
            await Assert.ThrowsAsync<ForbiddenException>(() => scope.Calendar.AddHolidayAsync(request));

        db.Current.As(UserRole.FacultyAdmin, seed.AdminId);
        using (var scope = db.NewScope())
        {
            await scope.Calendar.AddHolidayAsync(request);
            await Assert.ThrowsAsync<ConflictException>(() => scope.Calendar.AddHolidayAsync(request));
        }

        db.Current.As(UserRole.Student, seed.MehmetUserId);
        using (var scope = db.NewScope())
            Assert.Single(await scope.Calendar.ListHolidaysAsync(2026));
    }

    [Fact]
    public async Task ExamPeriod_EndBeforeStart_IsRejected_AndDeleteWorks()
    {
        using var db = new TestDb();
        var seed = TestData.Seed(db);
        db.Current.As(UserRole.FacultyAdmin, seed.AdminId);
        using var scope = db.NewScope();

        await Assert.ThrowsAsync<DomainValidationException>(() => scope.Calendar.AddExamPeriodAsync(new ExamPeriodRequest
        {
            Name = "Vize", StartDate = new DateOnly(2026, 11, 20), EndDate = new DateOnly(2026, 11, 10)
        }));

        var period = await scope.Calendar.AddExamPeriodAsync(new ExamPeriodRequest
        {
            Name = "Vize", StartDate = new DateOnly(2026, 11, 9), EndDate = new DateOnly(2026, 11, 13)
        });
        Assert.Single(await scope.Calendar.ListExamPeriodsAsync(2026));

        await scope.Calendar.DeleteExamPeriodAsync(period.Id);
        Assert.Empty(await scope.Calendar.ListExamPeriodsAsync(2026));
    }

    [Fact]
    public async Task ExamPeriod_ExemptsWeekFromMinimumRule()
    {
        using var db = new TestDb();
        var seed = TestData.Seed(db);

        db.Current.As(UserRole.FacultyAdmin, seed.AdminId);
        using (var scope = db.NewScope())
            await scope.Calendar.AddExamPeriodAsync(new ExamPeriodRequest
            {
                Name = "Vize", StartDate = new DateOnly(2026, 11, 9), EndDate = new DateOnly(2026, 11, 13)
            });

        db.Current.As(UserRole.Student, seed.MehmetUserId);
        var request = new SaveWorkPlanRequest
        {
            Year = 2026, Month = 11,
            Days = new[] { 3, 17, 24 }.Select(d => new WorkPlanDayInput { Date = new DateOnly(2026, 11, d) }).ToList()
        };
        using (var scope = db.NewScope())
        {
            var plan = await scope.WorkPlans.SaveMyPlanAsync(request);
            Assert.Equal(3, plan.PlannedDays);
        }
    }

    [Fact]
    public async Task PastMonthsAndPastDays_CannotBeCorrected_EvenByTheFacultyAdmin()
    {
        using var db = new TestDb();
        var seed = TestData.Seed(db);
        int septemberId;
        using (var ctx = db.NewContext())
        {
            var september = new MonthlyWorkPlan { StudentProfileId = seed.MehmetId, Year = 2026, Month = 9, Status = WorkPlanStatus.Submitted, LastSavedAt = db.Clock.UtcNow };
            foreach (var d in new[] { 8, 15, 22 }) september.Days.Add(new WorkPlanDay { Date = new DateOnly(2026, 9, d) });
            var october = new MonthlyWorkPlan { StudentProfileId = seed.MehmetId, Year = 2026, Month = 10, Status = WorkPlanStatus.Submitted, LastSavedAt = db.Clock.UtcNow };
            foreach (var d in new[] { 1, 6, 13, 20, 27 }) october.Days.Add(new WorkPlanDay { Date = new DateOnly(2026, 10, d) });
            ctx.WorkPlans.AddRange(september, october);
            ctx.SaveChanges();
            septemberId = september.Id;
        }

        db.Current.As(UserRole.FacultyAdmin, seed.AdminId);
        using var scope = db.NewScope();
        await Assert.ThrowsAsync<ConflictException>(() =>
            scope.WorkPlans.RequestRevisionAsync(septemberId, new RequestRevisionRequest { Note = "Eylül değişmeli" }));
        await Assert.ThrowsAsync<ConflictException>(() => scope.WorkPlans.SaveForStudentAsync(seed.MehmetId, new SaveWorkPlanRequest
        {
            Year = 2026, Month = 9, CorrectionNote = "Düzeltme",
            Days = new[] { 8, 15 }.Select(d => new WorkPlanDayInput { Date = new DateOnly(2026, 9, d) }).ToList()
        }));

        // Ekim (içinde bulunulan ay): 13 Ekim geçmiş bir gün, çıkarılamaz; 27 Ekim değiştirilebilir.
        // (Haftalık en az gün kuralı için her haftada bir gün bulunur; 1 Ekim'in haftası da Ekim'e sayılır.)
        await Assert.ThrowsAsync<ConflictException>(() => scope.WorkPlans.SaveForStudentAsync(seed.MehmetId, new SaveWorkPlanRequest
        {
            Year = 2026, Month = 10, CorrectionNote = "Düzeltme",
            Days = new[] { 1, 6, 20, 27 }.Select(d => new WorkPlanDayInput { Date = new DateOnly(2026, 10, d) }).ToList()
        }));
        var corrected = await scope.WorkPlans.SaveForStudentAsync(seed.MehmetId, new SaveWorkPlanRequest
        {
            Year = 2026, Month = 10, CorrectionNote = "27 yerine 28 Ekim",
            Days = new[] { 1, 6, 13, 20, 28 }.Select(d => new WorkPlanDayInput { Date = new DateOnly(2026, 10, d) }).ToList()
        });
        Assert.Equal(5, corrected.Days.Count);
    }
}
