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
    /// Çalışma tarihleri (Excel 2): her kişinin çalıştığı her gün ayrı satırda; ikinci sayfada kişi bazında özet.
    /// Ay verilirse o ay, verilmezse dönemin tamamı.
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

    /// <summary>Yalnızca Excel dosyasında yer alan ikinci sayfa.</summary>
    [JsonIgnore]
    public ReportTable? SecondSheet { get; init; }
}

public sealed record ReportFile(byte[] Content, string ContentType, string FileName);
