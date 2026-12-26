using IskurAuto.Core.Enums;

namespace IskurAuto.Core.Models;

/// <summary>
/// Öğrenci arama kriterleri (belge madde 10: bölüm, sorumlu personel, yıl, çalışma durumu vb. filtreler).
/// Bir kriter null ise o filtre uygulanmaz. Rol kapsamı (örn. bölüm başkanı sadece kendi bölümü)
/// kullanıcı girdisiyle değil, servis katmanında zorla bu alanlara yazılır.
/// </summary>
public class StudentSearchCriteria
{
    public int? StudentId { get; set; }
    public int? DepartmentId { get; set; }
    public int? AdvisorUserId { get; set; }
    public int? WorkUnitId { get; set; }
    public int? RegistrationYear { get; set; }

    /// <summary>true: yalnızca aktifler, false: yalnızca pasifler, null: hepsi.</summary>
    public bool? IsActive { get; set; }

    /// <summary>Ad-soyad, öğrenci no veya e-posta içinde aranacak metin.</summary>
    public string? Text { get; set; }
}

public class UserSearchCriteria
{
    public UserRole? Role { get; set; }
    public int? DepartmentId { get; set; }
    public bool? IsActive { get; set; }
    public string? RegistryNumber { get; set; }
}

public class AuditLogSearchCriteria
{
    public int? UserId { get; set; }
    public string? Action { get; set; }
    public string? EntityName { get; set; }
    public DateTime? FromUtc { get; set; }
    public DateTime? ToUtc { get; set; }
}

public class WorkPlanSearchCriteria
{
    /// <summary>Yıl ve ay boşsa dönemin bütün planları.</summary>
    public int? Year { get; set; }
    public int? Month { get; set; }
    public int? StudentId { get; set; }
    public int? DepartmentId { get; set; }
    public int? AdvisorUserId { get; set; }
    public WorkPlanStatus? Status { get; set; }

    /// <summary>Yalnızca gönderilmiş (geçerli) planlar: Gönderildi, Düzenleme İstendi, Yeniden Gönderildi.</summary>
    public bool EffectiveOnly { get; set; }
}

public class LeaveSearchCriteria
{
    public int? Year { get; set; }

    /// <summary>Yıl ile birlikte verilirse yalnızca o ayın izinleri.</summary>
    public int? Month { get; set; }
    public int? StudentId { get; set; }
    public int? DepartmentId { get; set; }
    public int? AdvisorUserId { get; set; }
    public LeaveStatus? Status { get; set; }
}

public class AbsenceSearchCriteria
{
    public int? Year { get; set; }
    public int? Month { get; set; }
    public int? StudentId { get; set; }
    public int? DepartmentId { get; set; }
    public int? AdvisorUserId { get; set; }
}

public class AttendanceSearchCriteria
{
    public DateOnly? Date { get; set; }
    public int? Year { get; set; }
    public int? Month { get; set; }
    public int? SessionId { get; set; }
    public int? StudentId { get; set; }
    public int? DepartmentId { get; set; }
    public int? AdvisorUserId { get; set; }
    public bool IncludeVoided { get; set; }
}

public class StudentTaskSearchCriteria
{
    public int? StudentId { get; set; }
    public int? DepartmentId { get; set; }
    public int? AdvisorUserId { get; set; }
    public StudentTaskStatus? Status { get; set; }

    /// <summary>Atanma yılı.</summary>
    public int? Year { get; set; }

    /// <summary>Doluysa yalnızca bu tarihten önce bitmesi gerekirken hâlâ açık olan görevler.</summary>
    public DateOnly? OverdueBefore { get; set; }
}

public class AbsenceNoticeSearchCriteria
{
    public int? StudentId { get; set; }
    public int? DepartmentId { get; set; }
    public int? AdvisorUserId { get; set; }
    public bool UnreadOnly { get; set; }
    public int? Year { get; set; }
    public int? Month { get; set; }
}

public class TerminationSearchCriteria
{
    public int? StudentId { get; set; }
    public int? DepartmentId { get; set; }
    public int? Year { get; set; }
}
