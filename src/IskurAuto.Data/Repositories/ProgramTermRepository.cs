using IskurAuto.Core.Entities;
using IskurAuto.Core.Interfaces;
using IskurAuto.Data.Context;
using Microsoft.EntityFrameworkCore;

namespace IskurAuto.Data.Repositories;

public class ProgramTermRepository : GenericRepository<ProgramTerm>, IProgramTermRepository
{
    public ProgramTermRepository(IskurAutoDbContext context) : base(context) { }

    public Task<ProgramTerm?> GetActiveAsync(CancellationToken ct = default)
        => Context.ProgramTerms.FirstOrDefaultAsync(t => t.IsActive, ct);

    public async Task<IReadOnlyList<ProgramTerm>> ListAsync(CancellationToken ct = default)
        => await Context.ProgramTerms.AsNoTracking().OrderByDescending(t => t.Year).ToListAsync(ct);

    public async Task<IReadOnlyList<ProgramTerm>> ListForStudentAsync(int userId, CancellationToken ct = default)
        => await Context.ProgramTerms.AsNoTracking()
            .Where(t => Context.StudentProfiles.IgnoreQueryFilters().Any(s => s.UserId == userId && s.ProgramTermId == t.Id))
            .OrderByDescending(t => t.Year).ToListAsync(ct);

    public async Task CloseOpenParticipationsAsync(int termId, DateOnly endDate, string reason, CancellationToken ct = default)
    {
        // Dönem süzgeci seçili döneme bakar; arşive geçen dönemin kayıtlarına doğrudan ulaşmak için kapatılır.
        var open = await Context.ProgramParticipations.IgnoreQueryFilters()
            .Where(p => p.EndDate == null && p.StudentProfile.ProgramTermId == termId)
            .ToListAsync(ct);
        foreach (var p in open)
        {
            p.EndDate = endDate < p.StartDate ? p.StartDate : endDate;
            p.EndReason = reason;
        }
    }
}
