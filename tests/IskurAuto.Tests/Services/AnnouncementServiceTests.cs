using IskurAuto.Core.Enums;
using IskurAuto.Core.Exceptions;
using IskurAuto.Service.DTOs;
using IskurAuto.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace IskurAuto.Tests.Services;

/// <summary>Duyurular: sekreter herkese ya da seçili bölüm/birimlere duyuru yayımlar; alıcılar bildirim alır.</summary>
public class AnnouncementServiceTests
{
    [Fact]
    public async Task ToEveryone_ReachesAllStudentsAndStaff_ButNotTheAuthor()
    {
        using var db = new TestDb();
        var seed = TestData.Seed(db);
        db.Current.As(UserRole.FacultyAdmin, seed.AdminId);

        using (var scope = db.NewScope())
        {
            var a = await scope.Announcements.PublishAsync(new CreateAnnouncementRequest
            {
                Title = "Yarıyıl tatili", Body = "Ocak ayında program iki hafta ara verecektir.", Audience = AnnouncementAudience.Everyone
            });
            Assert.Equal("Herkes", a.TargetLabel);
            Assert.Equal(5, a.RecipientCount);   // 2 öğrenci + birim sorumlusu + 2 sorumlu personel
        }

        using var verify = db.NewContext();
        var recipients = await verify.AnnouncementRecipients.Select(r => r.UserId).ToListAsync();
        Assert.Contains(seed.MehmetUserId, recipients);
        Assert.Contains(seed.ElifUserId, recipients);
        Assert.Contains(seed.HeadId, recipients);
        Assert.DoesNotContain(seed.AdminId, recipients);
        Assert.Equal(5, await verify.Notifications.CountAsync(n => n.Type == NotificationType.Announcement));

        db.Current.As(UserRole.Student, seed.MehmetUserId);
        using var student = db.NewScope();
        var mine = Assert.Single(await student.Announcements.ListMineAsync());
        Assert.Equal("Yarıyıl tatili", mine.Title);
    }

    [Fact]
    public async Task ToADepartmentOrUnit_ReachesOnlyThatGroup()
    {
        using var db = new TestDb();
        var seed = TestData.Seed(db);
        db.Current.As(UserRole.FacultyAdmin, seed.AdminId);

        using (var scope = db.NewScope())
        {
            var students = await scope.Announcements.PublishAsync(new CreateAnnouncementRequest
            {
                Title = "Bölüm toplantısı", Body = "Cuma 10:00'da bölüm toplantısı.", Audience = AnnouncementAudience.Students,
                DepartmentIds = [seed.YmId]
            });
            Assert.Equal(1, students.RecipientCount);       // yalnızca Elif
            Assert.Contains("Yazılım Mühendisliği", students.TargetLabel);

            // Laboratuvardaki öğrenciler (Mehmet) ve onların sorumlu personeli.
            var lab = await scope.Announcements.PublishAsync(new CreateAnnouncementRequest
            {
                Title = "Laboratuvar bakımı", Body = "Salı günü laboratuvar kapalıdır.", Audience = AnnouncementAudience.Everyone,
                WorkUnitIds = [seed.LabId]
            });
            Assert.Equal(2, lab.RecipientCount);
        }

        db.Current.As(UserRole.Student, seed.ElifUserId);
        using (var elif = db.NewScope())
            Assert.Equal("Bölüm toplantısı", Assert.Single(await elif.Announcements.ListMineAsync()).Title);

        db.Current.As(UserRole.Advisor, seed.AdvisorId, seed.BmId);
        using (var advisor = db.NewScope())
            Assert.Equal("Laboratuvar bakımı", Assert.Single(await advisor.Announcements.ListMineAsync()).Title);

        db.Current.As(UserRole.FacultyAdmin, seed.AdminId);
        using var admin = db.NewScope();
        Assert.Equal(2, (await admin.Announcements.ListAsync()).Count);
    }

    [Fact]
    public async Task OnlyTheFacultyAdminPublishes_AndAnEmptyAudienceIsRejected()
    {
        using var db = new TestDb();
        var seed = TestData.Seed(db);
        var request = new CreateAnnouncementRequest { Title = "Deneme", Body = "Metin", Audience = AnnouncementAudience.Students, WorkUnitIds = [seed.LibraryId] };

        db.Current.As(UserRole.DepartmentHead, seed.HeadId, seed.BmId);
        using (var scope = db.NewScope())
            await Assert.ThrowsAsync<ForbiddenException>(() => scope.Announcements.PublishAsync(request));

        db.Current.As(UserRole.FacultyAdmin, seed.AdminId);
        using var admin = db.NewScope();
        await Assert.ThrowsAsync<DomainValidationException>(() => admin.Announcements.PublishAsync(request));   // kütüphanede öğrenci yok
        await Assert.ThrowsAsync<DomainValidationException>(() => admin.Announcements.PublishAsync(new CreateAnnouncementRequest { Title = " ", Body = "x" }));
    }
}
