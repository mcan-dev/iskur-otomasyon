using System.ComponentModel.DataAnnotations;

namespace IskurAuto.Service.DTOs;

public class ProgramTermDto
{
    public int Id { get; set; }
    /// <summary>Akademik yılın başladığı yıl (2026 → 2026-2027 dönemi).</summary>
    public int Year { get; set; }
    /// <summary>"2026-2027"</summary>
    public string Label { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    /// <summary>Çalışılan gün başına ödenecek tutar (TL).</summary>
    public decimal DailyWage { get; set; }
    public bool IsActive { get; set; }
    public DateTime? ArchivedAt { get; set; }
}

/// <summary>Yeni program dönemi. Başlatılınca önceki dönem arşive geçer (salt okunur).</summary>
public class StartTermRequest
{
    [Range(2000, 2100)]
    public int Year { get; set; }

    [StringLength(150)]
    public string? Name { get; set; }

    public DateOnly StartDate { get; set; }

    public DateOnly EndDate { get; set; }

    /// <summary>Günlük ücret (TL). Boşsa mevcut dönemin ücreti korunur.</summary>
    public decimal? DailyWage { get; set; }
}

/// <summary>Etkin dönemin adı ve tarihleri düzeltilebilir.</summary>
public class UpdateTermRequest
{
    [StringLength(150)]
    public string? Name { get; set; }

    public DateOnly StartDate { get; set; }

    public DateOnly EndDate { get; set; }

    /// <summary>Günlük ücret (TL). Boşsa mevcut dönemin ücreti korunur.</summary>
    public decimal? DailyWage { get; set; }
}
