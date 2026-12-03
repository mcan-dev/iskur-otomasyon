using IskurAuto.Core.Entities;
using IskurAuto.Core.Exceptions;
using IskurAuto.Core.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace IskurAuto.Data.Context;

/// <summary>
/// Uygulamanın EF Core veritabanı bağlamı. Aynı zamanda <see cref="IUnitOfWork"/> görevi görür:
/// servisler yalnızca Core'daki arayüzü bilir, EF Core'u bilmez.
/// </summary>
public class IskurAutoDbContext : DbContext, IUnitOfWork
{
    // Dönem süzgeci: öğrenci ve öğrenciye bağlı tüm kayıtlar seçili döneme (seçim yoksa etkin döneme) göre süzülür.
    // Dönem bağlamı verilmezse (testler, tasarım zamanı araçları) süzgeç kapalıdır.
    private readonly bool _termFilterOn;
    private readonly int? _termId;

    public IskurAutoDbContext(DbContextOptions<IskurAutoDbContext> options, ITermContext? term = null) : base(options)
    {
        _termFilterOn = term is not null;
        _termId = term?.SelectedTermId;
    }

    public DbSet<Department> Departments => Set<Department>();
    public DbSet<WorkUnit> WorkUnits => Set<WorkUnit>();
    public DbSet<User> Users => Set<User>();
    public DbSet<StudentProfile> StudentProfiles => Set<StudentProfile>();
    public DbSet<ProgramParticipation> ProgramParticipations => Set<ProgramParticipation>();
    public DbSet<StudentUnitAssignment> StudentUnitAssignments => Set<StudentUnitAssignment>();
    public DbSet<AdvisorAssignment> AdvisorAssignments => Set<AdvisorAssignment>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<Holiday> Holidays => Set<Holiday>();
    public DbSet<ExamPeriod> ExamPeriods => Set<ExamPeriod>();
    public DbSet<StudentCourseDay> StudentCourseDays => Set<StudentCourseDay>();
    public DbSet<MonthlyWorkPlan> WorkPlans => Set<MonthlyWorkPlan>();
    public DbSet<WorkPlanDay> WorkPlanDays => Set<WorkPlanDay>();
    public DbSet<LeaveRequest> LeaveRequests => Set<LeaveRequest>();
    public DbSet<Absence> Absences => Set<Absence>();
    public DbSet<SystemSetting> SystemSettings => Set<SystemSetting>();
    public DbSet<AttendanceSession> AttendanceSessions => Set<AttendanceSession>();
    public DbSet<AttendanceRecord> AttendanceRecords => Set<AttendanceRecord>();
    public DbSet<StudentTask> StudentTasks => Set<StudentTask>();
    public DbSet<TaskEvaluation> TaskEvaluations => Set<TaskEvaluation>();
    public DbSet<AbsenceNotice> AbsenceNotices => Set<AbsenceNotice>();
    public DbSet<TerminationDecision> TerminationDecisions => Set<TerminationDecision>();
    public DbSet<PasswordResetToken> PasswordResetTokens => Set<PasswordResetToken>();
    public DbSet<ProgramTerm> ProgramTerms => Set<ProgramTerm>();
    public DbSet<WorkPlanRevision> WorkPlanRevisions => Set<WorkPlanRevision>();
    public DbSet<LeaveAllowanceChange> LeaveAllowanceChanges => Set<LeaveAllowanceChange>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<Announcement> Announcements => Set<Announcement>();
    public DbSet<AnnouncementTarget> AnnouncementTargets => Set<AnnouncementTarget>();
    public DbSet<AnnouncementRecipient> AnnouncementRecipients => Set<AnnouncementRecipient>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Tablo ayarları ayrı IEntityTypeConfiguration sınıflarındadır (Configurations klasörü).
        // Neden: bu dosya her yeni tabloyla şişmez; her tablonun kuralı kendi dosyasında okunur.
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(IskurAutoDbContext).Assembly);

        ApplyTermFilters(modelBuilder);

        // Veritabanı tablo ve sütun adları Türkçedir; kod tarafındaki adlar değişmez.
        TurkishNaming.Apply(modelBuilder);
    }

    /// <summary>
    /// Öğrenciye bağlı her tablo yalnızca seçili dönemin kayıtlarını döndürür. Böylece yeni dönemde sistem
    /// "boş" başlar (personel ve bölümler kalır), geçmiş dönemler seçilerek aynen görüntülenebilir.
    /// İfadeler bu bağlamın alanlarını kullandığı için EF her istekte güncel değeri parametre olarak verir.
    /// </summary>
    private void ApplyTermFilters(ModelBuilder b)
    {
        b.Entity<StudentProfile>().HasQueryFilter(s =>
            !_termFilterOn || (_termId == null ? s.ProgramTerm.IsActive : s.ProgramTermId == _termId));
        b.Entity<ProgramParticipation>().HasQueryFilter(x =>
            !_termFilterOn || (_termId == null ? x.StudentProfile.ProgramTerm.IsActive : x.StudentProfile.ProgramTermId == _termId));
        b.Entity<StudentUnitAssignment>().HasQueryFilter(x =>
            !_termFilterOn || (_termId == null ? x.StudentProfile.ProgramTerm.IsActive : x.StudentProfile.ProgramTermId == _termId));
        b.Entity<AdvisorAssignment>().HasQueryFilter(x =>
            !_termFilterOn || (_termId == null ? x.StudentProfile.ProgramTerm.IsActive : x.StudentProfile.ProgramTermId == _termId));
        b.Entity<StudentCourseDay>().HasQueryFilter(x =>
            !_termFilterOn || (_termId == null ? x.StudentProfile.ProgramTerm.IsActive : x.StudentProfile.ProgramTermId == _termId));
        b.Entity<MonthlyWorkPlan>().HasQueryFilter(x =>
            !_termFilterOn || (_termId == null ? x.StudentProfile.ProgramTerm.IsActive : x.StudentProfile.ProgramTermId == _termId));
        b.Entity<WorkPlanDay>().HasQueryFilter(x =>
            !_termFilterOn || (_termId == null ? x.MonthlyWorkPlan.StudentProfile.ProgramTerm.IsActive : x.MonthlyWorkPlan.StudentProfile.ProgramTermId == _termId));
        b.Entity<WorkPlanRevision>().HasQueryFilter(x =>
            !_termFilterOn || (_termId == null ? x.MonthlyWorkPlan.StudentProfile.ProgramTerm.IsActive : x.MonthlyWorkPlan.StudentProfile.ProgramTermId == _termId));
        b.Entity<LeaveRequest>().HasQueryFilter(x =>
            !_termFilterOn || (_termId == null ? x.StudentProfile.ProgramTerm.IsActive : x.StudentProfile.ProgramTermId == _termId));
        b.Entity<LeaveAllowanceChange>().HasQueryFilter(x =>
            !_termFilterOn || (_termId == null ? x.StudentProfile.ProgramTerm.IsActive : x.StudentProfile.ProgramTermId == _termId));
        b.Entity<Absence>().HasQueryFilter(x =>
            !_termFilterOn || (_termId == null ? x.StudentProfile.ProgramTerm.IsActive : x.StudentProfile.ProgramTermId == _termId));
        b.Entity<AttendanceRecord>().HasQueryFilter(x =>
            !_termFilterOn || (_termId == null ? x.StudentProfile.ProgramTerm.IsActive : x.StudentProfile.ProgramTermId == _termId));
        b.Entity<StudentTask>().HasQueryFilter(x =>
            !_termFilterOn || (_termId == null ? x.StudentProfile.ProgramTerm.IsActive : x.StudentProfile.ProgramTermId == _termId));
        b.Entity<TaskEvaluation>().HasQueryFilter(x =>
            !_termFilterOn || (_termId == null ? x.StudentTask.StudentProfile.ProgramTerm.IsActive : x.StudentTask.StudentProfile.ProgramTermId == _termId));
        b.Entity<AbsenceNotice>().HasQueryFilter(x =>
            !_termFilterOn || (_termId == null ? x.StudentProfile.ProgramTerm.IsActive : x.StudentProfile.ProgramTermId == _termId));
        // Duyurular döneme aittir (öğrenciye değil); hedef ve alıcı satırları duyurunun dönemini izler.
        b.Entity<Announcement>().HasQueryFilter(x =>
            !_termFilterOn || (_termId == null ? x.ProgramTerm.IsActive : x.ProgramTermId == _termId));
        b.Entity<AnnouncementTarget>().HasQueryFilter(x =>
            !_termFilterOn || (_termId == null ? x.Announcement.ProgramTerm.IsActive : x.Announcement.ProgramTermId == _termId));
        b.Entity<AnnouncementRecipient>().HasQueryFilter(x =>
            !_termFilterOn || (_termId == null ? x.Announcement.ProgramTerm.IsActive : x.Announcement.ProgramTermId == _termId));
        b.Entity<TerminationDecision>().HasQueryFilter(x =>
            !_termFilterOn || (_termId == null ? x.StudentProfile.ProgramTerm.IsActive : x.StudentProfile.ProgramTermId == _termId));
    }

    /// <summary>Arşiv (geçmiş) dönem görüntülenirken bile yazılabilen kayıtlar: denetim izi, şifre sıfırlama, kişisel bildirim okuma.</summary>
    private static bool AllowedInArchive(object entity)
        => entity is AuditLog or PasswordResetToken or Notification;

    /// <summary>Geçmiş dönem salt okunurdur: seçili dönem etkin değilse değişiklik kaydedilmez.</summary>
    private void EnsureTermIsWritable()
    {
        if (!_termFilterOn || _termId is not int termId) return;

        var hasChanges = ChangeTracker.Entries().Any(e =>
            (e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted) && !AllowedInArchive(e.Entity));
        if (!hasChanges) return;

        var isActive = ProgramTerms.Where(t => t.Id == termId).Select(t => t.IsActive).FirstOrDefault();
        if (!isActive)
            throw new ForbiddenException("Geçmiş dönem kayıtları yalnızca görüntülenebilir; değişiklik yapılamaz. Üst çubuktan etkin dönemi seçin.");
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        EnsureTermIsWritable();
        StampTimestamps();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        EnsureTermIsWritable();
        StampTimestamps();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public async Task<IUnitOfWorkTransaction> BeginTransactionAsync(CancellationToken cancellationToken = default)
        => new EfTransaction(await Database.BeginTransactionAsync(cancellationToken));

    /// <summary>CreatedAt / UpdatedAt alanlarını otomatik doldurur.</summary>
    private void StampTimestamps()
    {
        var now = DateTime.UtcNow;
        foreach (var entry in ChangeTracker.Entries<BaseEntity>())
        {
            if (entry.State == EntityState.Added)
                entry.Entity.CreatedAt = now;
            else if (entry.State == EntityState.Modified)
                entry.Entity.UpdatedAt = now;
        }
    }

    /// <summary>EF Core işlemini Core'un soyut arayüzüne saran küçük adaptör.</summary>
    private sealed class EfTransaction : IUnitOfWorkTransaction
    {
        private readonly IDbContextTransaction _inner;

        public EfTransaction(IDbContextTransaction inner) => _inner = inner;

        public Task CommitAsync(CancellationToken cancellationToken = default)
            => _inner.CommitAsync(cancellationToken);

        public ValueTask DisposeAsync() => _inner.DisposeAsync();
    }
}
