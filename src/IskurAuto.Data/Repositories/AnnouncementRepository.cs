using IskurAuto.Core.Entities;
using IskurAuto.Core.Enums;
using IskurAuto.Core.Interfaces;
using IskurAuto.Data.Context;
using Microsoft.EntityFrameworkCore;

namespace IskurAuto.Data.Repositories;

public class AnnouncementRepository : GenericRepository<Announcement>, IAnnouncementRepository
{
    public AnnouncementRepository(IskurAutoDbContext context) : base(context) { }

    public async Task<IReadOnlyList<Announcement>> ListAsync(int take, CancellationToken ct = default)
        => await Context.Announcements.AsNoTracking()
            .Include(a => a.CreatedByUser)
            .Include(a => a.Targets).ThenInclude(t => t.Department)
            .Include(a => a.Targets).ThenInclude(t => t.WorkUnit)
            .OrderByDescending(a => a.PublishedAt).ThenByDescending(a => a.Id)
            .Take(take)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<Announcement>> ListForUserAsync(int userId, int take, CancellationToken ct = default)
        => await Context.Announcements.AsNoTracking()
            .Include(a => a.CreatedByUser)
            .Include(a => a.Targets).ThenInclude(t => t.Department)
            .Include(a => a.Targets).ThenInclude(t => t.WorkUnit)
            .Where(a => a.Recipients.Any(r => r.UserId == userId))
            .OrderByDescending(a => a.PublishedAt).ThenByDescending(a => a.Id)
            .Take(take)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<int>> ResolveRecipientsAsync(AnnouncementAudience audience, IReadOnlyCollection<int> departmentIds,
        IReadOnlyCollection<int> workUnitIds, CancellationToken ct = default)
    {
        var everywhere = departmentIds.Count == 0 && workUnitIds.Count == 0;
        var result = new HashSet<int>();

        // Öğrenci profilleri dönem süzgecinden geçer: yalnızca seçili (etkin) dönemin öğrencileri.
        var students = Context.StudentProfiles.AsNoTracking()
            .Where(s => s.Participations.Any(p => p.EndDate == null))
            .Where(s => everywhere
                || departmentIds.Contains(s.DepartmentId)
                || s.UnitAssignments.Any(u => u.EndDate == null && workUnitIds.Contains(u.WorkUnitId)));

        if (audience is AnnouncementAudience.Everyone or AnnouncementAudience.Students)
            result.UnionWith(await students.Select(s => s.UserId).ToListAsync(ct));

        if (audience is AnnouncementAudience.Everyone or AnnouncementAudience.Staff)
        {
            result.UnionWith(await Context.Users.AsNoTracking()
                .Where(u => u.IsActive && u.Role != UserRole.Student)
                .Where(u => everywhere || (u.DepartmentId != null && departmentIds.Contains(u.DepartmentId.Value)))
                .Select(u => u.Id).ToListAsync(ct));

            if (workUnitIds.Count > 0)
                result.UnionWith(await Context.AdvisorAssignments.AsNoTracking()
                    .Where(a => a.EndDate == null && a.AdvisorUser.IsActive
                        && a.StudentProfile.UnitAssignments.Any(u => u.EndDate == null && workUnitIds.Contains(u.WorkUnitId)))
                    .Select(a => a.AdvisorUserId).Distinct().ToListAsync(ct));
        }

        return result.ToList();
    }
}
