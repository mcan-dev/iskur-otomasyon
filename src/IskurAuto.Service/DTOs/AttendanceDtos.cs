using System.ComponentModel.DataAnnotations;
using IskurAuto.Core.Enums;
using IskurAuto.Service.Attendance;

namespace IskurAuto.Service.DTOs;

public class CreateSessionRequest
{
    public DateOnly Date { get; set; }

    public TimeOnly StartTime { get; set; }

    public TimeOnly EndTime { get; set; }

    [StringLength(150)]
    public string? Title { get; set; }

    /// <summary>Boşsa fakülte geneli. Birim sorumlusu için her zaman kendi bölümü kullanılır.</summary>
    public int? DepartmentId { get; set; }
}

public class SessionDto
{
    public int Id { get; set; }
    public DateOnly Date { get; set; }
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }
    public string? Title { get; set; }
    public int? DepartmentId { get; set; }
    public string? DepartmentName { get; set; }
    public string CreatedByName { get; set; } = string.Empty;
    public bool IsClosed { get; set; }
    public bool IsActiveNow { get; set; }
}

public class QrCodeDto
{
    public int SessionId { get; set; }

    /// <summary>Karekoda yazılacak metin.</summary>
    public string Token { get; set; } = string.Empty;

    /// <summary>Bilgisayardan giriş için karekodun altında gösterilen 6 haneli kod (karekodla birlikte yenilenir).</summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>Bu zamandan sonra ekranın yeni karekod istemesi gerekir.</summary>
    public DateTime RefreshAtUtc { get; set; }

    public int WindowSeconds { get; set; }
}

/// <summary>Devam kaydı: telefonla okutulan karekod (Token) ya da bilgisayardan yazılan 6 haneli kod (Code).</summary>
public class CheckInRequest
{
    public string? Token { get; set; }

    public string? Code { get; set; }
}

public class ManualAttendanceRequest
{
    public int StudentId { get; set; }

    public int SessionId { get; set; }

    [Required, StringLength(500, MinimumLength = 3)]
    public string Reason { get; set; } = string.Empty;
}

public class VoidAttendanceRequest
{
    [Required, StringLength(500, MinimumLength = 3)]
    public string Reason { get; set; } = string.Empty;
}

public class AttendanceDto
{
    public int Id { get; set; }
    public int StudentId { get; set; }
    public string StudentName { get; set; } = string.Empty;
    public string DepartmentName { get; set; } = string.Empty;
    public int SessionId { get; set; }
    public DateOnly Date { get; set; }
    public TimeOnly SessionStart { get; set; }
    public TimeOnly SessionEnd { get; set; }
    public DateTime CheckedInAt { get; set; }
    public bool IsManual { get; set; }
    public string? ManualReason { get; set; }
    public string? CreatedByName { get; set; }
    public bool IsVoided { get; set; }
    public DateTime? VoidedAt { get; set; }
    public string? VoidedByName { get; set; }
    public string? VoidReason { get; set; }
}

public class AttendanceQuery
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

public class PlannedDayDto
{
    public DateOnly Date { get; set; }
    public PlannedDayOutcome Outcome { get; set; }
}

public class AttendanceComparisonDto
{
    public int StudentId { get; set; }
    public int Year { get; set; }
    public int Month { get; set; }
    public bool HasApprovedPlan { get; set; }
    public decimal PlannedDays { get; set; }
    public decimal AttendedDays { get; set; }
    public decimal LeaveDays { get; set; }
    public decimal RecordedAbsenceDays { get; set; }
    public decimal MissingDays { get; set; }

    /// <summary>Gerçekleşen çalışma saati: devam kaydı olan gün sayısı x günlük saat.</summary>
    public decimal WorkedHours { get; set; }

    public decimal DailyHours { get; set; }
    public IReadOnlyList<PlannedDayDto> Days { get; set; } = Array.Empty<PlannedDayDto>();
}

/// <summary>
/// Mesai karekod saatleri. Sabah mesai başlangıcında ve akşam mesai bitişinde fakültedeki monitörlerde karekod gösterilir;
/// saatleri fakülte sekreteri belirler.
/// </summary>
public class AttendanceScheduleDto
{
    public TimeOnly MorningStart { get; set; } = new(8, 0);
    public TimeOnly MorningEnd { get; set; } = new(9, 0);
    public TimeOnly EveningStart { get; set; } = new(16, 30);
    public TimeOnly EveningEnd { get; set; } = new(17, 30);
}

public enum DisplayWindow
{
    /// <summary>Şu an karekod gösterilmiyor.</summary>
    Closed = 0,
    Morning = 1,
    Evening = 2
}

/// <summary>Monitör ekranının durumu: şu anki pencere ve varsa güncel karekod.</summary>
public class AttendanceDisplayDto
{
    public DisplayWindow Window { get; set; }

    /// <summary>"Sabah mesai girişi", "Akşam mesai çıkışı" veya kapalıyken bilgi metni.</summary>
    public string Title { get; set; } = string.Empty;

    public TimeOnly? WindowStart { get; set; }
    public TimeOnly? WindowEnd { get; set; }

    /// <summary>Kapalıyken sıradaki pencerenin açıklaması (örn. "Bugün 16:30").</summary>
    public string? NextWindow { get; set; }

    public QrCodeDto? Qr { get; set; }
    public AttendanceScheduleDto Schedule { get; set; } = new();
}
