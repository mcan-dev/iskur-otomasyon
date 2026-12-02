using IskurAuto.Core.Entities;

namespace IskurAuto.Core.Interfaces;

public interface IProgramTermRepository : IRepository<ProgramTerm>
{
    Task<ProgramTerm?> GetActiveAsync(CancellationToken ct = default);

    Task<IReadOnlyList<ProgramTerm>> ListAsync(CancellationToken ct = default);

    /// <summary>Verilen dönemdeki açık program katılımlarını kapatır (dönem arşive geçerken).</summary>
    Task CloseOpenParticipationsAsync(int termId, DateOnly endDate, string reason, CancellationToken ct = default);
}

/// <summary>
/// İsteğin hangi dönemi görüntülediği. Personel üst çubuktan geçmiş bir dönem seçebilir; öğrenci her zaman
/// etkin dönemdedir. Veritabanı bağlamı bu değere göre öğrenci verisini süzer ve arşiv dönemde yazmayı engeller.
/// </summary>
public interface ITermContext
{
    /// <summary>Seçili dönem; null ise etkin dönem.</summary>
    int? SelectedTermId { get; }
}
