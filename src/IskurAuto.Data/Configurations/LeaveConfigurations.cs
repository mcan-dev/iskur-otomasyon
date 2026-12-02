using IskurAuto.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace IskurAuto.Data.Configurations;

public class LeaveRequestConfiguration : IEntityTypeConfiguration<LeaveRequest>
{
    public void Configure(EntityTypeBuilder<LeaveRequest> b)
    {
        b.ToTable("LeaveRequests");
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Reason).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.CancelNote).HasMaxLength(1000);
        b.Property(x => x.DaysCounted).HasPrecision(5, 2);

        b.HasIndex(x => new { x.StudentProfileId, x.StartDate });

        b.HasOne(x => x.StudentProfile).WithMany()
            .HasForeignKey(x => x.StudentProfileId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.CancelledByUser).WithMany()
            .HasForeignKey(x => x.CancelledByUserId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class AbsenceConfiguration : IEntityTypeConfiguration<Absence>
{
    public void Configure(EntityTypeBuilder<Absence> b)
    {
        b.ToTable("Absences");
        b.Property(x => x.Type).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Note).HasMaxLength(500);
        b.Property(x => x.RevokeReason).HasMaxLength(500);
        b.Ignore(x => x.IsRevoked);

        b.HasIndex(x => new { x.StudentProfileId, x.Date }).IsUnique().HasFilter("[RevokedAt] IS NULL")
            .HasDatabaseName("UX_Absences_OneActivePerStudentDay");

        b.HasOne(x => x.StudentProfile).WithMany()
            .HasForeignKey(x => x.StudentProfileId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.RecordedByUser).WithMany()
            .HasForeignKey(x => x.RecordedByUserId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.RevokedByUser).WithMany()
            .HasForeignKey(x => x.RevokedByUserId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class SystemSettingConfiguration : IEntityTypeConfiguration<SystemSetting>
{
    public void Configure(EntityTypeBuilder<SystemSetting> b)
    {
        b.ToTable("SystemSettings");
        b.Property(x => x.Key).IsRequired().HasMaxLength(100);
        b.Property(x => x.Value).IsRequired().HasMaxLength(500);
        b.HasIndex(x => x.Key).IsUnique();
    }
}

public class LeaveAllowanceChangeConfiguration : IEntityTypeConfiguration<LeaveAllowanceChange>
{
    public void Configure(EntityTypeBuilder<LeaveAllowanceChange> b)
    {
        b.ToTable("LeaveAllowanceChanges");
        b.Property(x => x.Reason).IsRequired().HasMaxLength(500);
        b.HasOne(x => x.StudentProfile).WithMany()
            .HasForeignKey(x => x.StudentProfileId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.ByUser).WithMany()
            .HasForeignKey(x => x.ByUserId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => x.StudentProfileId);
    }
}
