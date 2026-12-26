using System.Text.Json.Serialization;

namespace IskurAuto.Service.Reports;

public enum ReportKind
{
    /// <summary>Aylık çalışma: öğrenci, bölüm veya fakülte düzeyinde; planlanan ve gerçekleşen karşılaştırması ve toplam saat.</summary>
    MonthlyWork = 1,

    /// <summary>Yıllık çalışma saati: her öğrenci için ay ay ve toplam.</summary>
    YearlyWork = 2,

    LeaveAndAbsence = 3,

    /// <summary>Sorumlu personel bazında öğrenci ve görev özeti.</summary>
    Advisor = 4,

    /// <summary>Aktif ve pasif öğrenci listesi.</summary>
    StudentList = 5,

    NearLeaveLimit = 6,

    /// <summary>İlişik kesme değerlendirmesi gerektiren durumlar. Karar vermez, yalnızca inceleme listesi çıkarır.</summary>
    TerminationReview = 7,

    /// <summary>Ay sonu öğrenci bazında döküm / özet icmal (T.C. kimlik no ve IBAN içerir).</summary>
    MonthlyStatement = 8,

    /// <summary>Detaylı puantaj: her gün için 1 = çalıştı, İ = izinli, G = gelmedi; plansız gün boş.</summary>
    DetailedTimesheet = 9,

    /// <summary>
    /// Ödeme özeti (Excel 1): T.C. kimlik no, ad soyad, telefon, IBAN, çalışma saati ve ödenecek tutar.
    /// Ay verilirse o ay, verilmezse dönemin tamamı.
    /// </summary>
    PaymentSummary = 10,

    /// <summary>
    /// Çalışma tarihleri: her öğrenci tek satırda, ayın günleri yan yana; çalıştığı gün 1, çalışmadığı gün 0.
    /// </summary>
    WorkDates = 11
}

public enum ReportFormat
{
    Csv = 1,
    Xlsx = 2
}

/// <summary>Ekranda gösterilen ve dosyaya aktarılan, tüm raporlar için ortak tablo biçimi.</summary>
public sealed class ReportTable
{
    public string Title { get; init; } = string.Empty;

    public IReadOnlyList<string> Columns { get; init; } = Array.Empty<string>();

    public IReadOnlyList<IReadOnlyList<object?>> Rows { get; init; } = Array.Empty<IReadOnlyList<object?>>();

    /// <summary>Excel sayfasının adı; boşsa başlıktan üretilir.</summary>
    [JsonIgnore]
    public string? SheetName { get; init; }

    /// <summary>Tablonun altında gösterilen kısa açıklama (ör. hücre kodlarının anlamı).</summary>
    public string? Note { get; init; }

    /// <summary>Gün sütunları olan puantaj raporlarında günlerin yeri, adı ve hafta sonları.</summary>
    public DayColumns? DayColumns { get; init; }
}

/// <param name="First">İlk gün sütununun sırası (0 tabanlı).</param>
/// <param name="NameColumn">Ad soyad sütunu; Excel'de buraya kadar olan sütunlar sabit kalır.</param>
/// <param name="Weekdays">Gün kısaltmaları: Pt, Sa, Ça, Pe, Cu, Ct, Pz.</param>
public sealed record DayColumns(int First, int NameColumn, IReadOnlyList<string> Weekdays, IReadOnlyList<bool> Weekend)
{
    private static readonly string[] Names = { "Pz", "Pt", "Sa", "Ça", "Pe", "Cu", "Ct" };

    public static string ShortName(DateOnly date) => Names[(int)date.DayOfWeek];

    public static bool IsWeekend(DateOnly date) => date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;

    public static DayColumns ForMonth(int year, int month, int first, int nameColumn)
    {
        var days = Enumerable.Range(1, DateTime.DaysInMonth(year, month)).Select(d => new DateOnly(year, month, d)).ToList();
        return new DayColumns(first, nameColumn, days.Select(ShortName).ToList(), days.Select(IsWeekend).ToList());
    }
}

public sealed record ReportFile(byte[] Content, string ContentType, string FileName);
