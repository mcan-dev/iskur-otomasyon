namespace IskurAuto.Core.Enums;

/// <summary>
/// Aylık plan akışı: Taslak → Gönderildi → Düzenleme İstendi → Yeniden Gönderildi. Planlar onaylanmaz;
/// gönderilen plan geçerlidir. Fakülte sekreteri notla düzenleme isteyebilir ya da planı notla düzeltebilir.
/// </summary>
public enum WorkPlanStatus
{
    /// <summary>Kaydedildi, gönderilmedi. Taslak günler izin ve devam üretmez.</summary>
    Draft = 0,

    Submitted = 1,

    /// <summary>Sekreter notla düzenleme istedi. Öğrenci yeniden gönderene kadar son gönderilen sürüm geçerlidir.</summary>
    RevisionRequested = 2,

    Resubmitted = 3
}

public static class WorkPlanStatusRules
{
    /// <summary>Gönderilmiş (geçerli) plan mı? İzin, devam, puantaj ve raporlar yalnızca geçerli planlara bakar.</summary>
    public static bool IsEffective(this WorkPlanStatus status)
        => status is WorkPlanStatus.Submitted or WorkPlanStatus.RevisionRequested or WorkPlanStatus.Resubmitted;
}

/// <summary>Plan geçmişindeki işlem türü.</summary>
public enum WorkPlanAction
{
    DraftSaved = 1,
    Submitted = 2,
    RevisionRequested = 3,
    Resubmitted = 4,
    Corrected = 5
}
