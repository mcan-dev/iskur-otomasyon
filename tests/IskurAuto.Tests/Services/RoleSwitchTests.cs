using IskurAuto.Core.Entities;
using IskurAuto.Core.Enums;
using IskurAuto.Core.Exceptions;
using IskurAuto.Service.DTOs;
using IskurAuto.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace IskurAuto.Tests.Services;

/// <summary>
/// Rol değişimi: bölüm başkanı ve başkan yardımcısı aynı zamanda öğretim elemanıdır; tek hesapla girip rol değiştirir.
/// Bölüm yönetimini fakülte sekreteri belirler.
/// </summary>
public class RoleSwitchTests
{
    private static async Task<int> AddDeputyAsync(TestDb db, SeedResult seed)
    {
        using var ctx = db.NewContext();
        var deputy = new User
        {
            FullName = "Deniz Ak", RegistryNumber = "300009", Email = "deputy@test.local",
            PasswordHash = db.Hasher.Hash(TestData.Password), Role = UserRole.DeputyHead, DepartmentId = seed.BmId
        };
        ctx.Users.Add(deputy);
        await ctx.SaveChangesAsync();
        return deputy.Id;
    }

    [Fact]
    public async Task DepartmentHead_CanSwitchToAdvisor_AndBack()
    {
        using var db = new TestDb();
        var seed = TestData.Seed(db);
        db.Current.As(UserRole.DepartmentHead, seed.HeadId, seed.BmId);
        using var scope = db.NewScope();

        var advisor = await scope.Auth.SwitchRoleAsync(new SwitchRoleRequest { Role = UserRole.Advisor });
        Assert.Equal("Advisor", advisor.User.Role);
        Assert.Equal(new[] { "DepartmentHead", "Advisor" }, advisor.User.AvailableRoles);

        db.Current.As(UserRole.Advisor, seed.HeadId, seed.BmId);
        var head = await scope.Auth.SwitchRoleAsync(new SwitchRoleRequest { Role = UserRole.DepartmentHead });
        Assert.Equal("DepartmentHead", head.User.Role);
    }

    [Fact]
    public async Task Deputy_WorksWithHeadsPermission_ButIsShownAsDeputy()
    {
        using var db = new TestDb();
        var seed = TestData.Seed(db);
        await AddDeputyAsync(db, seed);
        using var scope = db.NewScope();

        var login = await scope.Auth.LoginAsync(new LoginRequest { Username = "deputy@test.local", Password = TestData.Password, Kind = LoginKind.Staff });

        Assert.Equal("DepartmentHead", login.User.Role);
        Assert.Equal("DeputyHead", login.User.ActingRole);
        Assert.Equal(new[] { "DeputyHead", "Advisor" }, login.User.AvailableRoles);
    }

    [Theory]
    [InlineData(UserRole.DepartmentHead)]
    [InlineData(UserRole.FacultyAdmin)]
    public async Task Advisor_CannotSwitchToARoleTheyDoNotHave(UserRole wanted)
    {
        using var db = new TestDb();
        var seed = TestData.Seed(db);
        db.Current.As(UserRole.Advisor, seed.AdvisorId, seed.BmId);
        using var scope = db.NewScope();

        await Assert.ThrowsAsync<ForbiddenException>(() => scope.Auth.SwitchRoleAsync(new SwitchRoleRequest { Role = wanted }));
    }

    [Fact]
    public async Task DepartmentHead_CanBeAStudentsAdvisor_AndSeesOnlyThatStudentAsAdvisor()
    {
        using var db = new TestDb();
        var seed = TestData.Seed(db);
        db.Current.As(UserRole.FacultyAdmin, seed.AdminId);
        using (var scope = db.NewScope())
            await scope.Students.AssignAdvisorAsync(seed.MehmetId, new AssignAdvisorRequest { AdvisorRegistryNumber = "200001" });

        db.Current.As(UserRole.Advisor, seed.HeadId, seed.BmId);
        using (var scope = db.NewScope())
        {
            var mine = await scope.Students.SearchAsync(new StudentSearchQuery());
            Assert.Equal(seed.MehmetId, Assert.Single(mine.Items).Id);
        }
    }

    [Fact]
    public async Task SetManagement_ChangesHeadAndDeputies_FormerHeadBecomesAdvisor()
    {
        using var db = new TestDb();
        var seed = TestData.Seed(db);
        var deputyId = await AddDeputyAsync(db, seed);
        db.Current.As(UserRole.FacultyAdmin, seed.AdminId);

        using (var scope = db.NewScope())
        {
            var result = await scope.Users.SetManagementAsync(seed.BmId,
                new SetDepartmentManagementRequest { HeadUserId = seed.AdvisorId, DeputyUserIds = { seed.HeadId } });
            Assert.Equal(seed.AdvisorId, result.Head!.Id);
            Assert.Equal(seed.HeadId, Assert.Single(result.Deputies).Id);
        }

        using var verify = db.NewContext();
        var roles = await verify.Users.Where(u => u.DepartmentId == seed.BmId && u.Role != UserRole.Student).ToDictionaryAsync(u => u.Id, u => u.Role);
        Assert.Equal(UserRole.DepartmentHead, roles[seed.AdvisorId]);
        Assert.Equal(UserRole.DeputyHead, roles[seed.HeadId]);
        Assert.Equal(UserRole.Advisor, roles[deputyId]);
    }

    [Fact]
    public async Task SetManagement_RejectsOtherDepartmentsStaff_SamePersonTwice_AndNonAdmins()
    {
        using var db = new TestDb();
        var seed = TestData.Seed(db);
        using var scope = db.NewScope();

        db.Current.As(UserRole.FacultyAdmin, seed.AdminId);
        await Assert.ThrowsAsync<DomainValidationException>(() => scope.Users.SetManagementAsync(seed.BmId, new SetDepartmentManagementRequest { HeadUserId = seed.AdvisorYmId }));
        await Assert.ThrowsAsync<DomainValidationException>(() => scope.Users.SetManagementAsync(seed.BmId,
            new SetDepartmentManagementRequest { HeadUserId = seed.HeadId, DeputyUserIds = { seed.HeadId } }));

        db.Current.As(UserRole.DepartmentHead, seed.HeadId, seed.BmId);
        await Assert.ThrowsAsync<ForbiddenException>(() => scope.Users.ListManagementAsync());
    }

    [Fact]
    public void Roles_AreStoredInTurkish()
    {
        using var db = new TestDb();
        TestData.Seed(db);
        using var ctx = db.NewContext();

        var stored = ctx.Database.SqlQueryRaw<string>("SELECT DISTINCT Rol AS Value FROM Kullanicilar").ToList();

        Assert.Equal(new[] { "Bölüm Başkanı", "Fakülte Sekreteri", "Öğrenci", "Öğretim Elemanı" }.OrderBy(x => x), stored.OrderBy(x => x));
    }
}
