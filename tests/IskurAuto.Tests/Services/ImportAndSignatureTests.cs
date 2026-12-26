using System.IO.Compression;
using System.Text;
using IskurAuto.Core.Entities;
using IskurAuto.Core.Enums;
using IskurAuto.Core.Exceptions;
using IskurAuto.Service.DTOs;
using IskurAuto.Service.Import;
using IskurAuto.Service.Reports;
using IskurAuto.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace IskurAuto.Tests.Services;

/// <summary>İŞKUR yerleştirme listesinden toplu öğrenci ekleme.</summary>
public class StudentImportTests
{
    private static byte[] Csv(params string[] lines) => Encoding.UTF8.GetBytes(string.Join("\r\n", lines));

    [Theory]
    [InlineData("BİLGİSAYAR MÜHENDİSLİĞİ", "Bilgisayar Mühendisliği")]
    [InlineData("BİLGİSAYAR MÜHENDİSLİĞİ (İ.Ö) M.T.O.K", "Bilgisayar Mühendisliği")]
    [InlineData("Bilgisayar Müh.", "Bilgisayar Mühendisliği")]
    [InlineData("ELEKTRİK-ELEKTRONİK MÜHENDİSLİĞİ M.T.O.K", "Elektrik-Elektronik Mühendisliği")]
    [InlineData("METALURJİ", "Metalurji ve Malzeme Mühendisliği")]
    [InlineData("MAKİNE MÜHENDİSLİĞİ (İ.Ö)", "Makine Mühendisliği")]
    [InlineData("İİBF İKTİSAT", null)]
    [InlineData("MÜHENDİSLİĞİ", null)]
    public void DepartmentLabels_AreMatchedToFacultyDepartments(string label, string? expected)
    {
        var departments = new[]
        {
            new Department { Name = "Bilgisayar Mühendisliği", Code = "BM" }, new Department { Name = "Elektrik-Elektronik Mühendisliği", Code = "EEM" },
            new Department { Name = "Makine Mühendisliği", Code = "MAK" }, new Department { Name = "Mekatronik Mühendisliği", Code = "MEK" },
            new Department { Name = "Metalurji ve Malzeme Mühendisliği", Code = "MET" }
        };
        Assert.Equal(expected, PlacementListParser.MatchDepartment(label, departments)?.Name);
    }

    [Fact]
    public async Task Preview_ReadsExcel_FindsTheHeader_AndFlagsWhatIsMissing()
    {
        using var db = new TestDb();
        var seed = TestData.Seed(db);
        db.Current.As(UserRole.FacultyAdmin, seed.AdminId);
        using var scope = db.NewScope();
        // Gerçek listedeki gibi: numara sütunu yok, çalışma birimi sütunu var (okunmaz).
        var file = ReportFileWriter.ToXlsx(new ReportTable
        {
            Title = "Sayfa1", Columns = new[] { "Sıra", "ADI SOYADI", "CİNSİYET", "ÇALIŞACAĞI BİRİM", "BÖLÜM" },
            Rows = new[]
            {
                new object?[] { 1, "AYŞE IŞIK", "K", "Dekanlık", "BİLGİSAYAR MÜHENDİSLİĞİ (İ.Ö)" },
                new object?[] { 2, "ALİ ÇİÇEK", "E", "Bilgi İşlem", "TURİZM F GASTRONOMİ" }
            }
        });

        var preview = await scope.Import.PreviewAsync(file, "liste.xlsx", forNewTerm: true);

        Assert.Equal(2, preview.Rows.Count);
        Assert.Equal("Ayşe Işık", preview.Rows[0].FullName);
        Assert.Equal(seed.BmId, preview.Rows[0].DepartmentId);
        Assert.True(preview.Rows[0].IsEveningEducation);
        Assert.Equal(new[] { "Öğrenci no yok" }, preview.Rows[0].Problems);
        Assert.Null(preview.Rows[1].DepartmentId);
        Assert.Contains("Bölüm seçin", preview.Rows[1].Problems);
        Assert.Equal(3, preview.Rows[1].RowNumber);
    }

    [Fact]
    public async Task Import_PutsStudentsInTheirDepartments_WithoutUnit_AndTheFirstPasswordWorks()
    {
        using var db = new TestDb();
        var seed = TestData.Seed(db);
        db.Current.As(UserRole.FacultyAdmin, seed.AdminId);
        StudentImportResultDto result;
        using (var scope = db.NewScope())
        {
            var preview = await scope.Import.PreviewAsync(Csv(
                "Öğrenci No;Ad;Soyad;Bölüm;Telefon",
                "260000101;CEM;YURT;Bilgisayar Mühendisliği;0532 111 22 33",
                "260000102;DERYA;AY;Yazılım Mühendisliği;",
                "230000001;TEKRAR;KAYIT;Bilgisayar Mühendisliği;"), "liste.csv", forNewTerm: false);
            Assert.Equal((2, 1), (preview.Ready, preview.WithProblems));      // 230000001 bu dönemde zaten kayıtlı
            result = await scope.Import.ImportAsync(new StudentImportRequest { Rows = preview.Rows });
        }

        Assert.Equal((2, 0, 1), (result.Created, result.Returning, result.Skipped.Count));
        using (var ctx = db.NewContext())
        {
            var cem = await ctx.StudentProfiles.Include(s => s.User).Include(s => s.UnitAssignments).Include(s => s.Participations)
                .SingleAsync(s => s.StudentNumber == "260000101");
            Assert.Equal(seed.BmId, cem.DepartmentId);
            Assert.Equal("05321112233", cem.User.PhoneNumber);
            Assert.Empty(cem.UnitAssignments);
            Assert.Null(cem.NationalId);
            Assert.True(cem.IsActive);
        }

        // Dosyadaki ilk şifreyle girilir; T.C. kimlik no profilden bir kez yazılır.
        var accounts = SpreadsheetReader.Read(result.AccountsFile!, "x.xlsx");
        var row = accounts.Single(r => r.Cells[1] == "260000101").Cells;
        db.Current.Anonymous();
        int userId;
        using (var scope = db.NewScope())
            userId = (await scope.Auth.LoginAsync(new LoginRequest { Username = row[3], Password = row[4], Kind = LoginKind.Student })).User.Id;
        db.Current.As(UserRole.Student, userId);
        UpdateMyProfileRequest Profile(string? id) => new()
        {
            PhoneNumber = "05321112233", Iban = "TR400006200000000000000001", IbanHolderName = "Cem Yurt", ConfirmOwnIban = true, NationalId = id
        };
        using (var scope = db.NewScope())
        {
            await Assert.ThrowsAsync<DomainValidationException>(() => scope.Students.UpdateMyProfileAsync(Profile(null)));
            Assert.Equal("10000000146", (await scope.Students.UpdateMyProfileAsync(Profile("10000000146"))).NationalId);
        }
        using (var scope = db.NewScope())
            Assert.Equal("10000000146", (await scope.Students.UpdateMyProfileAsync(Profile("12345678950"))).NationalId);   // sonradan değişmez
    }

    [Fact]
    public async Task Import_IntoANewTerm_KeepsTheReturningStudentsAccount()
    {
        using var db = new TestDb();
        var seed = TestData.Seed(db);
        using (var ctx = db.NewContext())
        {
            (await ctx.Users.SingleAsync(u => u.Id == seed.MehmetUserId)).Email = "230000001@ogr.selcuk.edu.tr";
            await ctx.SaveChangesAsync();
        }
        db.Current.As(UserRole.FacultyAdmin, seed.AdminId);
        StudentImportPreviewDto preview;
        using (var scope = db.NewScope())
        {
            preview = await scope.Import.PreviewAsync(Csv("Öğrenci No,Ad Soyad,Bölüm", "230000001,MEHMET ÖZTÜRK,Bilgisayar Mühendisliği"), "l.csv", forNewTerm: true);
            Assert.True(Assert.Single(preview.Rows).IsReturning);
            Assert.Equal(1, preview.Ready);
            await scope.Terms.StartNewAsync(new StartTermRequest { Year = 2027, StartDate = new DateOnly(2027, 9, 1), EndDate = new DateOnly(2028, 6, 30) });
        }
        using (var scope = db.NewScope())
        {
            var result = await scope.Import.ImportAsync(new StudentImportRequest { Rows = preview.Rows });
            Assert.Equal((0, 1), (result.Created, result.Returning));
            Assert.Null(result.AccountsFile);
        }
        using (var ctx = db.NewContext())
        {
            var profile = await ctx.StudentProfiles.Include(s => s.Participations).SingleAsync();     // yeni dönemde yalnızca o var
            Assert.Equal(seed.MehmetUserId, profile.UserId);
            Assert.Equal("12345678950", profile.NationalId);
            Assert.Equal(new DateOnly(2027, 9, 1), profile.Participations.Single().StartDate);
        }
        db.Current.Anonymous();
        using var login = db.NewScope();
        await login.Auth.LoginAsync(new LoginRequest { Username = "230000001@ogr.selcuk.edu.tr", Password = TestData.Password, Kind = LoginKind.Student });
    }

    [Fact]
    public async Task Preview_RejectsUnreadableFiles_AndOtherRoles()
    {
        using var db = new TestDb();
        var seed = TestData.Seed(db);
        using var scope = db.NewScope();
        db.Current.As(UserRole.FacultyAdmin, seed.AdminId);
        await Assert.ThrowsAsync<DomainValidationException>(() => scope.Import.PreviewAsync(new byte[] { 1, 2, 3 }, "resim.png", true));
        await Assert.ThrowsAsync<DomainValidationException>(() => scope.Import.PreviewAsync(new byte[] { (byte)'P', (byte)'K', 3, 4, 5 }, "bozuk.xlsx", true));
        await Assert.ThrowsAsync<DomainValidationException>(() => scope.Import.PreviewAsync(Csv("a;b", "1;2"), "l.csv", true));
        db.Current.As(UserRole.DepartmentHead, seed.HeadId, seed.BmId);
        await Assert.ThrowsAsync<ForbiddenException>(() => scope.Import.PreviewAsync(Csv("Ad Soyad;Bölüm", "x;y"), "l.csv", true));
    }
}

/// <summary>Fakülte dışı birimlerin imza çizelgesi ve çoklu görev verme.</summary>
public class SignatureSheetTests
{
    private static readonly DateOnly WorkDay = new(2026, 10, 6);
    private static readonly DateOnly LeaveDay = new(2026, 10, 7);

    private static async Task<(TestDb, SeedResult)> CreateAsync()
    {
        var db = new TestDb();
        var seed = TestData.Seed(db);
        using var ctx = db.NewContext();
        (await ctx.WorkUnits.SingleAsync(u => u.Id == seed.LabId)).IsExternal = true;
        ctx.WorkPlans.Add(new MonthlyWorkPlan
        {
            StudentProfileId = seed.MehmetId, Year = 2026, Month = 10, Status = WorkPlanStatus.Submitted, LastSavedAt = DateTime.UtcNow, SubmittedAt = DateTime.UtcNow,
            Days = { new WorkPlanDay { Date = WorkDay }, new WorkPlanDay { Date = LeaveDay }, new WorkPlanDay { Date = new DateOnly(2026, 10, 30) } }
        });
        ctx.LeaveRequests.Add(new LeaveRequest { StudentProfileId = seed.MehmetId, StartDate = LeaveDay, EndDate = LeaveDay, DaysCounted = 1, AppliedOn = WorkDay, Status = LeaveStatus.Approved });
        await ctx.SaveChangesAsync();
        db.Current.As(UserRole.FacultyAdmin, seed.AdminId);
        return (db, seed);
    }

    [Fact]
    public async Task Sheet_LeavesOnlyWorkDaysOpen_AndHatchesTheRestInExcel()
    {
        var (db, seed) = await CreateAsync();
        using var _ = db;
        using var scope = db.NewScope();

        var sheet = await scope.Signatures.GetAsync(seed.LabId, 2026, 10);

        Assert.Equal(22, sheet.Days.Count);                              // Ekim 2026: 22 hafta içi gün
        var cells = Assert.Single(sheet.Students).Cells.Zip(sheet.Days, (c, d) => (c, d.Date)).ToList();
        Assert.Equal(new[] { WorkDay, new DateOnly(2026, 10, 30) }, cells.Where(x => x.c == "Work").Select(x => x.Date).ToArray());
        Assert.Equal(LeaveDay, cells.Single(x => x.c == "Leave").Date);
        Assert.Equal(19, cells.Count(x => x.c == "Off"));

        var file = await scope.Signatures.ExportAsync(seed.LabId, 2026, 10);
        Assert.Equal("imza-cizelgesi-bilgisayar-laboratuvari-2026-10.xlsx", file.FileName);
        using var zip = new ZipArchive(new MemoryStream(file.Content));
        using var reader = new StreamReader(zip.GetEntry("xl/worksheets/sheet1.xml")!.Open());
        var xml = reader.ReadToEnd();
        Assert.Equal(20, xml.Split($"s=\"{(int)CellStyle.Hatched}\"").Length - 1);   // 19 çalışılmayan + 1 izinli gün
        Assert.Contains("Mehmet Öztürk", xml);
        Assert.Contains("orientation=\"landscape\"", xml);
    }

    [Fact]
    public async Task SavedSignatures_BecomeAttendance_AndCanBeRemoved()
    {
        var (db, seed) = await CreateAsync();
        using var _ = db;
        SaveSignaturesRequest Change(DateOnly date, bool signed) => new()
        {
            Year = 2026, Month = 10, Changes = { new SignatureChangeDto { StudentId = seed.MehmetId, Date = date, Signed = signed } }
        };

        using (var scope = db.NewScope())
        {
            var sheet = await scope.Signatures.SaveSignaturesAsync(seed.LabId, Change(WorkDay, true));
            Assert.Contains("Signed", sheet.Students[0].Cells);
            var report = await scope.Reports.GetAsync(ReportKind.PaymentSummary, new ReportQuery { Year = 2026, Month = 10 });
            Assert.Equal(1375m, Assert.Single(report.Rows)[5]);          // imzalanan gün ödemeye yansır
        }
        using (var scope = db.NewScope())
        {
            await Assert.ThrowsAsync<DomainValidationException>(() => scope.Signatures.SaveSignaturesAsync(seed.LabId, Change(LeaveDay, true)));
            await Assert.ThrowsAsync<DomainValidationException>(() => scope.Signatures.SaveSignaturesAsync(seed.LabId, Change(new DateOnly(2026, 10, 8), true)));
            await Assert.ThrowsAsync<DomainValidationException>(() => scope.Signatures.SaveSignaturesAsync(seed.LabId, Change(new DateOnly(2026, 10, 30), true)));   // gelecek gün
            var sheet = await scope.Signatures.SaveSignaturesAsync(seed.LabId, Change(WorkDay, false));
            Assert.DoesNotContain("Signed", sheet.Students[0].Cells);
        }
        using (var scope = db.NewScope())
            await Assert.ThrowsAsync<DomainValidationException>(() => scope.Signatures.GetAsync(seed.LibraryId, 2026, 10));   // fakülte içi birim
    }

    [Fact]
    public async Task OneTask_CanBeGivenToManyStudents_WithinTheRolesScope()
    {
        using var db = new TestDb();
        var seed = TestData.Seed(db);
        BulkAssignTaskRequest Request() => new() { StudentIds = { seed.MehmetId, seed.ElifId }, Title = "Envanter sayımı", DueDate = db.Clock.Today };

        db.Current.As(UserRole.FacultyAdmin, seed.AdminId);
        using (var scope = db.NewScope())
            Assert.Equal(2, (await scope.Tasks.AssignManyAsync(Request())).Assigned);

        db.Current.As(UserRole.DepartmentHead, seed.HeadId, seed.BmId);
        using (var scope = db.NewScope())
            await Assert.ThrowsAsync<DomainValidationException>(() => scope.Tasks.AssignManyAsync(Request()));    // Elif başka bölümde
        using var ctx = db.NewContext();
        Assert.Equal(2, await ctx.StudentTasks.CountAsync());
    }
}
