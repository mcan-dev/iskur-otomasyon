namespace IskurAuto.Core.Entities;

/// <summary>
/// Program dönemi (yılı). Personel, bölüm, birim, tatil ve ayarlar dönemden bağımsızdır; öğrenciler ve
/// öğrenciye bağlı tüm işlemler (plan, izin, devam, görev...) bir döneme aittir. Aynı anda tek bir dönem
/// etkindir; yeni dönem başlatılınca önceki dönem arşive geçer ve yalnızca görüntülenebilir.
/// </summary>
public class ProgramTerm : BaseEntity
{
    /// <summary>Dönemin yılı (ör. 2026). Benzersizdir.</summary>
    public int Year { get; set; }

    public string Name { get; set; } = string.Empty;

    public DateOnly StartDate { get; set; }

    /// <summary>Program bitişi. Bitiş tarihinin bulunduğu ay "son ay" sayılır (izin kuralı).</summary>
    public DateOnly EndDate { get; set; }

    /// <summary>Çalışılan her gün için öğrenciye ödenecek tutar (TL). Ödeme özeti bununla hesaplanır.</summary>
    public decimal DailyWage { get; set; } = DefaultDailyWage;

    public const decimal DefaultDailyWage = 1375m;

    public bool IsActive { get; set; }

    public DateTime? ArchivedAt { get; set; }
}
