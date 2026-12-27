using IskurAuto.Core.Interfaces;
using IskurAuto.Data.Context;
using IskurAuto.Data.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System.Security.Cryptography;
using System.Text;

namespace IskurAuto.Data;

/// <summary>
/// Data katmanının tüm bağımlılık kayıtları tek yerde. API'nin Program.cs'i yalnızca
/// <c>AddDataLayer(...)</c> der; hangi repository'nin hangi arayüze bağlandığını bilmek zorunda kalmaz.
/// </summary>
public static class DependencyInjection
{
    public static IServiceCollection AddDataLayer(this IServiceCollection services, string connectionString)
    {
        // SplitQuery: birden çok koleksiyon (günler, atamalar, düzeltmeler...) tek dev JOIN yerine ayrı küçük
        // sorgularla okunur. Tek sorguda 24 tablo birleşince SQL Server 30 saniyelik süreyi aşabiliyordu.
        services.AddDbContext<IskurAutoDbContext>(options => options.UseSqlServer(connectionString,
            sql => sql.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery)));

        // DbContext aynı zamanda IUnitOfWork'tür; aynı scoped örnek paylaşılır.
        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<IskurAutoDbContext>());

        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IStudentRepository, StudentRepository>();
        services.AddScoped<IProgramTermRepository, ProgramTermRepository>();
        services.AddScoped<INotificationRepository, NotificationRepository>();
        services.AddScoped<IAnnouncementRepository, AnnouncementRepository>();
        services.AddScoped<IDepartmentRepository, DepartmentRepository>();
        services.AddScoped<IWorkUnitRepository, WorkUnitRepository>();
        services.AddScoped<IAuditLogRepository, AuditLogRepository>();
        services.AddScoped<IHolidayRepository, HolidayRepository>();
        services.AddScoped<IExamPeriodRepository, ExamPeriodRepository>();
        services.AddScoped<IStudentCourseDayRepository, StudentCourseDayRepository>();
        services.AddScoped<IWorkPlanRepository, WorkPlanRepository>();
        services.AddScoped<ILeaveRepository, LeaveRepository>();
        services.AddScoped<IAbsenceRepository, AbsenceRepository>();
        services.AddScoped<ISystemSettingRepository, SystemSettingRepository>();
        services.AddScoped<IAttendanceSessionRepository, AttendanceSessionRepository>();
        services.AddScoped<IAttendanceRecordRepository, AttendanceRecordRepository>();
        services.AddScoped<IStudentTaskRepository, StudentTaskRepository>();
        services.AddScoped<IAbsenceNoticeRepository, AbsenceNoticeRepository>();
        services.AddScoped<ITerminationRepository, TerminationRepository>();
        services.AddScoped<IPasswordResetTokenRepository, PasswordResetTokenRepository>();

        return services;
    }

    /// <summary>
    /// Veritabanını hazırlar. Migration dosyaları varsa onları uygular; yoksa şemayı SQL Server'da
    /// doğrudan oluşturur (veritabanı yoksa o da oluşturulur).
    /// </summary>
    public static async Task InitializeDatabaseAsync(this IServiceProvider services, CancellationToken ct = default)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IskurAutoDbContext>();

        if (db.Database.GetMigrations().Any())
            await db.Database.MigrateAsync(ct);
        else
            await db.Database.EnsureCreatedAsync(ct);
    }

    /// <summary>
    /// Yalnızca geliştirmede kullanılır. Koddaki veritabanı yapısı (tablolar, sütunlar) veritabanında
    /// kurulu olandan farklıysa veritabanını siler; ardından <see cref="InitializeDatabaseAsync"/> onu
    /// yeni yapıyla, seeder da demo verisiyle yeniden kurar. Böylece yapı değişikliğinden sonra
    /// sıfırlama betiğini elle çalıştırmak gerekmez. Kurulu yapının özeti SemaSurumu tablosunda tutulur.
    /// Migration kullanılıyorsa hiçbir şey yapmaz (o durumda Migrate yapıyı kendisi günceller).
    /// </summary>
    /// <returns>Veritabanı silindiyse true.</returns>
    public static async Task<bool> ResetIfSchemaChangedAsync(this IServiceProvider services, CancellationToken ct = default)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IskurAutoDbContext>();

        if (db.Database.GetMigrations().Any() || !db.Database.IsSqlServer())
            return false;
        if (!await db.Database.CanConnectAsync(ct))
            return false;   // veritabanı henüz yok; EnsureCreated sıfırdan kuracak

        var expected = CurrentSchemaHash(db);
        string? installed = null;
        try
        {
            installed = await db.Database
                .SqlQueryRaw<string>("SELECT Ozet AS [Value] FROM SemaSurumu")
                .FirstOrDefaultAsync(ct);
        }
        catch (Exception)
        {
            // SemaSurumu tablosu yok: eski bir kurulum, yapısı bilinmiyor.
        }

        if (installed == expected)
            return false;

        await db.Database.EnsureDeletedAsync(ct);
        return true;
    }

    /// <summary>Kurulu veritabanı yapısının özetini SemaSurumu tablosuna yazar (yalnızca geliştirmede).</summary>
    public static async Task SaveSchemaHashAsync(this IServiceProvider services, CancellationToken ct = default)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IskurAutoDbContext>();
        if (db.Database.GetMigrations().Any() || !db.Database.IsSqlServer())
            return;

        var hash = CurrentSchemaHash(db);
        await db.Database.ExecuteSqlRawAsync(
            "IF OBJECT_ID(N'SemaSurumu', N'U') IS NULL CREATE TABLE SemaSurumu (Ozet nvarchar(64) NOT NULL); " +
            "DELETE FROM SemaSurumu; INSERT INTO SemaSurumu (Ozet) VALUES ({0});",
            new object[] { hash }, ct);
    }

    /// <summary>
    /// Demo verisinin sürümü. Örnek veri (DatabaseSeeder) değiştiğinde artırılır; özet değişeceği için
    /// geliştirme veritabanı bir kez sıfırlanıp yeni verilerle kurulur.
    /// </summary>
    public const string DemoDataVersion = "2026-12-27.1";

    private static string CurrentSchemaHash(IskurAutoDbContext db)
    {
        var script = db.Database.GenerateCreateScript() + "\n-- demo:" + DemoDataVersion;
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(script)));
    }
}
