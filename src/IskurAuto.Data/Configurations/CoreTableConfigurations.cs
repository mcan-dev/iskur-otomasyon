using IskurAuto.Core.Entities;
using IskurAuto.Core.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace IskurAuto.Data.Configurations;

// Ortak ilke: hiçbir ilişkide Cascade Delete kullanmıyoruz (DeleteBehavior.Restrict).
// Belge madde 9: "geçmiş kayıtlar silinmemeli". Bir bölüm/kullanıcı silinince bağlı
// geçmişin sessizce yok olması yerine veritabanı işlemi reddeder.

public class DepartmentConfiguration : IEntityTypeConfiguration<Department>
{
    public void Configure(EntityTypeBuilder<Department> b)
    {
        b.ToTable("Departments");
        b.Property(x => x.Name).IsRequired().HasMaxLength(150);
        b.Property(x => x.Code).IsRequired().HasMaxLength(20);
        b.HasIndex(x => x.Code).IsUnique();
    }
}

public class WorkUnitConfiguration : IEntityTypeConfiguration<WorkUnit>
{
    public void Configure(EntityTypeBuilder<WorkUnit> b)
    {
        b.ToTable("WorkUnits");
        b.Property(x => x.Name).IsRequired().HasMaxLength(150);
        b.Property(x => x.Description).HasMaxLength(500);
        b.HasIndex(x => x.Name).IsUnique();
    }
}

/// <summary>Kullanıcı rolünün veritabanındaki Türkçe karşılığı.</summary>
public static class RoleNames
{
    private static readonly Dictionary<UserRole, string> Names = new()
    {
        [UserRole.FacultyAdmin] = "Fakülte Sekreteri",
        [UserRole.DepartmentHead] = "Bölüm Başkanı",
        [UserRole.DeputyHead] = "Bölüm Başkan Yardımcısı",
        [UserRole.Advisor] = "Öğretim Elemanı",
        [UserRole.Student] = "Öğrenci"
    };

    public static string ToDb(UserRole role) => Names[role];

    public static UserRole FromDb(string value) => Names.First(n => n.Value == value).Key;
}

public class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> b)
    {
        b.ToTable("Users");
        b.Property(x => x.FullName).IsRequired().HasMaxLength(200);
        b.Property(x => x.Email).IsRequired().HasMaxLength(254);
        b.Property(x => x.PhoneNumber).HasMaxLength(20);
        b.Property(x => x.RegistryNumber).HasMaxLength(20);
        b.Property(x => x.PasswordHash).IsRequired().HasMaxLength(500);

        // Rol, Türkçe metin olarak saklanır ("Öğrenci", "Bölüm Başkanı"): veritabanını okuyan biri anlar ve
        // enum sırası değişse bile eski kayıtlar bozulmaz.
        b.Property(x => x.Role).HasConversion(r => RoleNames.ToDb(r), v => RoleNames.FromDb(v)).HasMaxLength(40).IsRequired();

        // Mükerrer kullanıcıyı uygulama kontrolüne ek olarak veritabanı da engeller.
        b.HasIndex(x => x.Email).IsUnique();
        b.HasIndex(x => x.RegistryNumber).IsUnique().HasFilter("[RegistryNumber] IS NOT NULL");

        b.HasOne(x => x.Department).WithMany()
            .HasForeignKey(x => x.DepartmentId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> b)
    {
        b.ToTable("AuditLogs");
        b.Property(x => x.UserEmail).HasMaxLength(254);
        b.Property(x => x.Action).IsRequired().HasMaxLength(100);
        b.Property(x => x.EntityName).IsRequired().HasMaxLength(100);
        b.Property(x => x.Details).HasMaxLength(1000);
        b.Property(x => x.IpAddress).HasMaxLength(45);   // IPv6 en fazla 45 karakter

        // Kullanıcıya bilerek yabancı anahtar bağlamıyoruz: denetim izi, kullanıcı kaydından bağımsız yaşar.
        b.HasIndex(x => x.OccurredAt);
        b.HasIndex(x => x.UserId);
    }
}

public class ProgramTermConfiguration : IEntityTypeConfiguration<ProgramTerm>
{
    public void Configure(EntityTypeBuilder<ProgramTerm> b)
    {
        b.ToTable("ProgramTerms");
        b.Property(x => x.Name).IsRequired().HasMaxLength(150);
        b.Property(x => x.DailyWage).HasPrecision(10, 2);
        b.HasIndex(x => x.Year).IsUnique();

        // Aynı anda yalnızca bir etkin dönem olabilir.
        b.HasIndex(x => x.IsActive).IsUnique().HasFilter("[IsActive] = 1")
            .HasDatabaseName("UX_ProgramTerms_OneActive");
    }
}

public class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> b)
    {
        b.ToTable("Notifications");
        b.Property(x => x.Type).HasConversion<string>().HasMaxLength(40);
        b.Property(x => x.Title).IsRequired().HasMaxLength(200);
        b.Property(x => x.Message).IsRequired().HasMaxLength(1000);
        b.Property(x => x.Link).HasMaxLength(200);
        b.HasOne(x => x.RecipientUser).WithMany()
            .HasForeignKey(x => x.RecipientUserId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.RecipientUserId, x.ReadAt });
    }
}
