using IskurAuto.Core.Enums;
using IskurAuto.Core.Exceptions;
using IskurAuto.Service.DTOs;
using IskurAuto.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace IskurAuto.Tests.Services;

/// <summary>
/// Program dönemleri: yeni yıl başlatılınca personel ve bölümler kalır, öğrenci verisi yeni dönemde boş başlar;
/// geçmiş dönem seçilerek aynen görüntülenir ama değiştirilemez.
/// </summary>
public class ProgramTermServiceTests
{
    private static StartTermRequest Term2027 => new()
    {
        Year = 2027, StartDate = new DateOnly(2027, 1, 4), EndDate = new DateOnly(2027, 12, 31)
    };

    private static CreateStudentRequest ReturningMehmet(int departmentId) => new()
    {
        FullName = "Mehmet Öztürk",
        Email = "mehmet@test.local",
        ObisPassword = "Obis2027",
        PhoneNumber = "05321112233",
        NationalId = "12345678950",
        StudentNumber = "230000001",
        DepartmentId = departmentId,
        RegistrationYear = 2023
    };

    [Fact]
    public async Task StartNew_ArchivesPreviousTerm_NewTermStartsEmpty_StaffAndDepartmentsRemain()
    {
        using var db = new TestDb();
        var seed = TestData.Seed(db);
        db.Current.As(UserRole.FacultyAdmin, seed.AdminId);

        using (var scope = db.NewScope())
        {
            var started = await scope.Terms.StartNewAsync(Term2027);
            Assert.True(started.IsActive);
            Assert.Equal("2027-2028 Dönemi", started.Name);
            Assert.Equal("2027-2028", started.Label);
        }

        using (var scope = db.NewScope())
        {
            var terms = await scope.Terms.ListAsync();
            Assert.Equal(2, terms.Count);
            Assert.Single(terms, t => t.IsActive);
            Assert.False(terms.Single(t => t.Year == 2026).IsActive);

            Assert.Equal(0, (await scope.Students.SearchAsync(new StudentSearchQuery())).TotalCount);
            Assert.Equal(2, (await scope.Departments.ListAsync(false)).Count);
            Assert.NotEmpty(await scope.Users.SearchAsync(new UserSearchQuery()));
        }

        // Arşive geçen dönemin açık katılımları dönem sonunda kapatılır.
        using var verify = db.NewContext();
        Assert.All(await verify.ProgramParticipations.IgnoreQueryFilters().ToListAsync(), p => Assert.NotNull(p.EndDate));
    }

    [Fact]
    public async Task ArchivedTerm_IsVisibleWhenSelected_ButCannotBeChanged()
    {
        using var db = new TestDb();
        var seed = TestData.Seed(db);
        db.Current.As(UserRole.FacultyAdmin, seed.AdminId);
        using (var scope = db.NewScope())
            await scope.Terms.StartNewAsync(Term2027);

        db.Term.SelectedTermId = seed.TermId;
        using var archive = db.NewScope();
        Assert.Equal(2, (await archive.Students.SearchAsync(new StudentSearchQuery())).TotalCount);

        var ex = await Assert.ThrowsAsync<ForbiddenException>(() =>
            archive.Students.SetLeaveAllowanceAsync(seed.MehmetId, new SetLeaveAllowanceRequest { Days = 6, Reason = "Fakülte kararı" }));
        Assert.Contains("Geçmiş dönem", ex.Message);
    }

    [Fact]
    public async Task ReturningStudent_GetsNewProfileInNewTerm_AndOldStudentsSeeOnlyTheirArchive()
    {
        using var db = new TestDb();
        var seed = TestData.Seed(db);
        db.Current.As(UserRole.FacultyAdmin, seed.AdminId);
        using (var scope = db.NewScope())
        {
            await scope.Terms.StartNewAsync(Term2027);
        }
        using (var scope = db.NewScope())
        {
            var created = await scope.Students.CreateAsync(ReturningMehmet(seed.BmId));
            Assert.Equal("mehmet@test.local", created.Email);
        }

        using (var verify = db.NewContext())
        {
            var profiles = await verify.StudentProfiles.IgnoreQueryFilters().Where(s => s.UserId == seed.MehmetUserId).ToListAsync();
            Assert.Equal(2, profiles.Count);        // aynı hesap, iki dönem
        }

        db.Current.Anonymous();
        using var login = db.NewScope();
        var ok = await login.Auth.LoginAsync(new LoginRequest { Username = "mehmet@test.local", Password = "Obis2027", Kind = LoginKind.Student });
        Assert.Equal("Student", ok.User.Role);

        // Elif yeni döneme kaydedilmedi: girer, yalnızca kayıtlı olduğu geçmiş dönemi görür ve değiştiremez.
        await login.Auth.LoginAsync(new LoginRequest { Username = "elif@test.local", Password = TestData.Password, Kind = LoginKind.Student });
        db.Current.As(UserRole.Student, seed.ElifUserId);
        using (var scope = db.NewScope())
        {
            var term = Assert.Single(await scope.Terms.ListAsync());
            Assert.Equal(seed.TermId, term.Id);
            await Assert.ThrowsAsync<NotFoundException>(() => scope.Students.GetMyProfileAsync());
        }
        db.Term.SelectedTermId = seed.TermId;
        using (var scope = db.NewScope())
        {
            Assert.Equal("Elif Yıldız", (await scope.Students.GetMyProfileAsync()).FullName);
            await Assert.ThrowsAnyAsync<Exception>(() => scope.CourseDays.SetMineAsync(new CourseDaysRequest { Days = new() { new() { Day = DayOfWeek.Monday } } }));
        }
    }

    [Fact]
    public async Task AcademicYearTerm_MaySpanTwoCalendarYears_ButNotThree()
    {
        using var db = new TestDb();
        var seed = TestData.Seed(db);
        db.Current.As(UserRole.FacultyAdmin, seed.AdminId);
        using var admin = db.NewScope();

        await Assert.ThrowsAsync<DomainValidationException>(() => admin.Terms.StartNewAsync(new StartTermRequest
        {
            Year = 2027, StartDate = new DateOnly(2027, 9, 1), EndDate = new DateOnly(2029, 6, 30)
        }));
        var started = await admin.Terms.StartNewAsync(new StartTermRequest
        {
            Year = 2027, StartDate = new DateOnly(2027, 9, 1), EndDate = new DateOnly(2028, 6, 30)
        });
        Assert.Equal("2027-2028 Dönemi", started.Name);
    }

    [Fact]
    public async Task StartNew_RequiresLaterYear_AndOnlyFacultyAdmin()
    {
        using var db = new TestDb();
        var seed = TestData.Seed(db);

        db.Current.As(UserRole.DepartmentHead, seed.HeadId, seed.BmId);
        using (var scope = db.NewScope())
            await Assert.ThrowsAsync<ForbiddenException>(() => scope.Terms.StartNewAsync(Term2027));

        db.Current.As(UserRole.FacultyAdmin, seed.AdminId);
        using var admin = db.NewScope();
        await Assert.ThrowsAsync<ConflictException>(() => admin.Terms.StartNewAsync(new StartTermRequest
        {
            Year = 2026, StartDate = new DateOnly(2026, 1, 1), EndDate = new DateOnly(2026, 12, 31)
        }));
        await Assert.ThrowsAsync<DomainValidationException>(() => admin.Terms.StartNewAsync(new StartTermRequest
        {
            Year = 2025, StartDate = new DateOnly(2025, 1, 1), EndDate = new DateOnly(2025, 12, 31)
        }));
    }
}
