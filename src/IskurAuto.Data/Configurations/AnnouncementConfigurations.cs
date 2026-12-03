using IskurAuto.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace IskurAuto.Data.Configurations;

public class AnnouncementConfiguration : IEntityTypeConfiguration<Announcement>
{
    public void Configure(EntityTypeBuilder<Announcement> b)
    {
        b.ToTable("Announcements");
        b.Property(x => x.Title).IsRequired().HasMaxLength(150);
        b.Property(x => x.Body).IsRequired().HasMaxLength(2000);
        b.Property(x => x.Audience).HasConversion<string>().HasMaxLength(20);
        b.HasOne(x => x.ProgramTerm).WithMany().HasForeignKey(x => x.ProgramTermId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.CreatedByUser).WithMany().HasForeignKey(x => x.CreatedByUserId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.ProgramTermId, x.PublishedAt });
    }
}

public class AnnouncementTargetConfiguration : IEntityTypeConfiguration<AnnouncementTarget>
{
    public void Configure(EntityTypeBuilder<AnnouncementTarget> b)
    {
        b.ToTable("AnnouncementTargets");
        b.HasOne(x => x.Announcement).WithMany(a => a.Targets).HasForeignKey(x => x.AnnouncementId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Department).WithMany().HasForeignKey(x => x.DepartmentId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.WorkUnit).WithMany().HasForeignKey(x => x.WorkUnitId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class AnnouncementRecipientConfiguration : IEntityTypeConfiguration<AnnouncementRecipient>
{
    public void Configure(EntityTypeBuilder<AnnouncementRecipient> b)
    {
        b.ToTable("AnnouncementRecipients");
        b.HasOne(x => x.Announcement).WithMany(a => a.Recipients).HasForeignKey(x => x.AnnouncementId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.AnnouncementId, x.UserId }).IsUnique();
        b.HasIndex(x => x.UserId);
    }
}
