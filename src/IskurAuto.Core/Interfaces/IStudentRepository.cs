using IskurAuto.Core.Entities;
using IskurAuto.Core.Models;

namespace IskurAuto.Core.Interfaces;

public interface IStudentRepository : IRepository<StudentProfile>
{
    /// <summary>
    /// Öğrenciyi tüm ilişkileriyle (kullanıcı, bölüm, katılım dönemleri, birim ve sorumlu personel geçmişi)
    /// getirir. Güncelleme için kullanılabilsin diye izlenen (tracked) halde döner.
    /// </summary>
    Task<StudentProfile?> GetDetailAsync(int studentId, CancellationToken ct = default);

    /// <summary>Kullanıcının herhangi bir dönemde program kaydı var mı?</summary>
    Task<bool> HasAnyProfileAsync(int userId, CancellationToken ct = default);

    /// <summary>Dönemde kayıtlı öğrenci ve T.C. kimlik numaraları (mükerrer denetimi için).</summary>
    Task<IReadOnlyList<(string Number, string? NationalId)>> ListIdentitiesAsync(int termId, CancellationToken ct = default);

    /// <summary>Kullanıcıların en son dönemdeki kayıtları (hangi dönem seçili olursa olsun).</summary>
    Task<IReadOnlyDictionary<int, StudentProfile>> LatestProfilesAsync(IReadOnlyCollection<int> userIds, CancellationToken ct = default);

    Task<StudentProfile?> GetDetailByUserIdAsync(int userId, CancellationToken ct = default);

    Task<bool> NationalIdExistsAsync(string nationalId, int? exceptStudentId = null, CancellationToken ct = default);

    Task<bool> StudentNumberExistsAsync(string studentNumber, int? exceptStudentId = null, CancellationToken ct = default);

    /// <summary>Filtreli ve sayfalı öğrenci listesi (salt okunur; izlenmez).</summary>
    Task<PagedResult<StudentProfile>> SearchAsync(
        StudentSearchCriteria criteria, PageRequest page, CancellationToken ct = default);

    /// <summary>Sayfalamadan, rapor için tüm eşleşen öğrenciler (salt okunur).</summary>
    Task<IReadOnlyList<StudentProfile>> ListAsync(StudentSearchCriteria criteria, CancellationToken ct = default);

    Task AddAllowanceChangeAsync(LeaveAllowanceChange change, CancellationToken ct = default);

    /// <summary>Öğrenciye özel izin hakkı değişiklikleri, yeniden eskiye.</summary>
    Task<IReadOnlyList<LeaveAllowanceChange>> GetAllowanceChangesAsync(int studentId, CancellationToken ct = default);
}
