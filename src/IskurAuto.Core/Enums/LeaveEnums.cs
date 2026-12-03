namespace IskurAuto.Core.Enums;

/// <summary>İzinler onay beklemez; kayıt ya geçerlidir ya da iptal edilmiştir.</summary>
public enum LeaveStatus
{
    Approved = 2,
    Cancelled = 4
}

/// <summary>İzin gerekçesi listeden seçilir; serbest açıklama yazılmaz.</summary>
public enum LeaveReason
{
    Personal = 1,
    Health = 2,
    Family = 3,
    Official = 4,
    Exam = 5,
    Other = 6
}

public enum AbsenceType
{
    Unexcused = 1,
    HealthReport = 2,
    Excused = 3
}
