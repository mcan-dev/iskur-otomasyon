using IskurAuto.Core.Entities;
using IskurAuto.Core.Interfaces;
using IskurAuto.Core.Models;
using IskurAuto.Data.Context;
using Microsoft.EntityFrameworkCore;

namespace IskurAuto.Data.Repositories;

public class StudentRepository : GenericRepository<StudentProfile>, IStudentRepository
{
    public StudentRepository(IskurAutoDbContext context) : base(context) { }

    public Task<StudentProfile?> GetDetailAsync(int studentId, CancellationToken ct = default)
        => WithDetails(Context.StudentProfiles).FirstOrDefaultAsync(s => s.Id == studentId, ct);

    public Task<bool> HasAnyProfileAsync(int userId, CancellationToken ct = default)
        => Context.StudentProfiles.IgnoreQueryFilters().AnyAsync(s => s.UserId == userId, ct);

    public async Task<IReadOnlyList<(string Number, string? NationalId)>> ListIdentitiesAsync(int termId, CancellationToken ct = default)
        => (await Context.StudentProfiles.IgnoreQueryFilters().Where(s => s.ProgramTermId == termId)
            .Select(s => new { s.StudentNumber, s.NationalId }).ToListAsync(ct))
            .Select(x => (x.StudentNumber, x.NationalId)).ToList();

    public async Task<IReadOnlyDictionary<int, StudentProfile>> LatestProfilesAsync(IReadOnlyCollection<int> userIds, CancellationToken ct = default)
        => userIds.Count == 0 ? new Dictionary<int, StudentProfile>()
            : (await Context.StudentProfiles.IgnoreQueryFilters().AsNoTracking()
                .Where(s => userIds.Contains(s.UserId)).OrderByDescending(s => s.ProgramTerm.Year).ToListAsync(ct))
                .GroupBy(s => s.UserId).ToDictionary(g => g.Key, g => g.First());

    public Task<StudentProfile?> GetDetailByUserIdAsync(int userId, CancellationToken ct = default)
        => WithDetails(Context.StudentProfiles).FirstOrDefaultAsync(s => s.UserId == userId, ct);

    public Task<bool> NationalIdExistsAsync(string nationalId, int? exceptStudentId = null, CancellationToken ct = default)
        => Context.StudentProfiles.AnyAsync(s => s.NationalId == nationalId && (exceptStudentId == null || s.Id != exceptStudentId), ct);

    public Task<bool> StudentNumberExistsAsync(string studentNumber, int? exceptStudentId = null, CancellationToken ct = default)
        => Context.StudentProfiles.AnyAsync(s => s.StudentNumber == studentNumber && (exceptStudentId == null || s.Id != exceptStudentId), ct);

    public async Task<PagedResult<StudentProfile>> SearchAsync(
        StudentSearchCriteria criteria, PageRequest page, CancellationToken ct = default)
    {
        var query = Context.StudentProfiles.AsNoTracking().AsQueryable();

        query = ApplyFilters(query, criteria);

        var total = await query.CountAsync(ct);

        // AsSplitQuery: birden çok koleksiyon Include edilince tek dev JOIN yerine
        // ayrı küçük sorgular çalıştırır (kartezyen patlamasını önler).
        var items = await query
            .Include(s => s.User)
            .Include(s => s.Department)
            .Include(s => s.Participations)
            .Include(s => s.UnitAssignments).ThenInclude(a => a.WorkUnit)
            .Include(s => s.AdvisorAssignments).ThenInclude(a => a.AdvisorUser)
            .AsSplitQuery()
            .OrderBy(s => s.User.FullName).ThenBy(s => s.Id)
            .Skip(page.Skip).Take(page.PageSize)
            .ToListAsync(ct);

        return new PagedResult<StudentProfile>
        {
            Items = items,
            TotalCount = total,
            Page = page.Page,
            PageSize = page.PageSize
        };
    }

    public async Task<IReadOnlyList<StudentProfile>> ListAsync(StudentSearchCriteria criteria, CancellationToken ct = default)
        => await ApplyFilters(Context.StudentProfiles.AsNoTracking(), criteria)
            .Include(s => s.User)
            .Include(s => s.Department)
            .Include(s => s.Participations)
            .Include(s => s.UnitAssignments).ThenInclude(a => a.WorkUnit)
            .Include(s => s.AdvisorAssignments).ThenInclude(a => a.AdvisorUser)
            .AsSplitQuery()
            .OrderBy(s => s.User.FullName).ThenBy(s => s.Id)
            .ToListAsync(ct);

    private static IQueryable<StudentProfile> ApplyFilters(IQueryable<StudentProfile> query, StudentSearchCriteria criteria)
    {
        if (criteria.StudentId.HasValue)
            query = query.Where(s => s.Id == criteria.StudentId.Value);

        if (criteria.DepartmentId.HasValue)
            query = query.Where(s => s.DepartmentId == criteria.DepartmentId.Value);

        if (criteria.RegistrationYear.HasValue)
            query = query.Where(s => s.RegistrationYear == criteria.RegistrationYear.Value);

        // "Şu anki" sorumlu personel/birim = bitiş tarihi boş olan atama.
        if (criteria.AdvisorUserId.HasValue)
            query = query.Where(s => s.AdvisorAssignments.Any(a =>
                a.EndDate == null && a.AdvisorUserId == criteria.AdvisorUserId.Value));

        if (criteria.WorkUnitId.HasValue)
            query = query.Where(s => s.UnitAssignments.Any(a =>
                a.EndDate == null && a.WorkUnitId == criteria.WorkUnitId.Value));

        // Aktif = açık katılım dönemi var.
        if (criteria.IsActive == true)
            query = query.Where(s => s.Participations.Any(p => p.EndDate == null));
        else if (criteria.IsActive == false)
            query = query.Where(s => !s.Participations.Any(p => p.EndDate == null));

        if (!string.IsNullOrWhiteSpace(criteria.Text))
        {
            // Kullanıcının yazdığı % ve _ karakterleri joker sayılmasın diye kaçışlanır.
            var pattern = $"%{EscapeLike(criteria.Text.Trim())}%";
            query = query.Where(s =>
                EF.Functions.Like(s.User.FullName, pattern, "\\") ||
                EF.Functions.Like(s.StudentNumber, pattern, "\\") ||
                EF.Functions.Like(s.User.Email, pattern, "\\"));
        }

        return query;
    }

    public async Task AddAllowanceChangeAsync(LeaveAllowanceChange change, CancellationToken ct = default)
        => await Context.LeaveAllowanceChanges.AddAsync(change, ct);

    public async Task<IReadOnlyList<LeaveAllowanceChange>> GetAllowanceChangesAsync(int studentId, CancellationToken ct = default)
        => await Context.LeaveAllowanceChanges.AsNoTracking().Include(c => c.ByUser)
            .Where(c => c.StudentProfileId == studentId)
            .OrderByDescending(c => c.CreatedAt).ThenByDescending(c => c.Id)
            .ToListAsync(ct);

    private static IQueryable<StudentProfile> WithDetails(IQueryable<StudentProfile> source)
        => source
            .Include(s => s.User)
            .Include(s => s.ProgramTerm)
            .Include(s => s.Department)
            .Include(s => s.Participations)
            .Include(s => s.UnitAssignments).ThenInclude(a => a.WorkUnit)
            .Include(s => s.AdvisorAssignments).ThenInclude(a => a.AdvisorUser)
            .AsSplitQuery();

    private static string EscapeLike(string input)
        => input.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_").Replace("[", "\\[");
}
