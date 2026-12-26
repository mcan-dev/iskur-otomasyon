using IskurAuto.Core.Enums;
using IskurAuto.Service.Reports;

namespace IskurAuto.Service.Common;

/// <summary>Denetim kaydı gibi kullanıcıya gösterilen kısa metinlerde kullanılan Türkçe adlar.</summary>
public static class TurkishText
{
    private static readonly string[] Months =
        { "Ocak", "Şubat", "Mart", "Nisan", "Mayıs", "Haziran", "Temmuz", "Ağustos", "Eylül", "Ekim", "Kasım", "Aralık" };

    public static string MonthYear(int year, int month) => $"{Months[month - 1]} {year}";

    public static string Role(UserRole role) => role switch
    {
        UserRole.Student => "Öğrenci",
        UserRole.Advisor => "Öğretim elemanı",
        UserRole.DepartmentHead => "Bölüm başkanı",
        UserRole.DeputyHead => "Bölüm başkan yardımcısı",
        UserRole.FacultyAdmin => "Fakülte sekreteri",
        _ => role.ToString()
    };

    public static string Report(ReportKind kind) => kind switch
    {
        ReportKind.MonthlyWork => "Aylık çalışma raporu",
        ReportKind.YearlyWork => "Yıllık çalışma raporu",
        ReportKind.LeaveAndAbsence => "İzin ve devamsızlık raporu",
        ReportKind.NearLeaveLimit => "İzin sınırına yaklaşanlar listesi",
        ReportKind.TerminationReview => "İlişik kesme inceleme listesi",
        ReportKind.Advisor => "Sorumlu personel özet raporu",
        ReportKind.StudentList => "Öğrenci listesi",
        ReportKind.MonthlyStatement => "Ay sonu dökümü (icmal)",
        ReportKind.DetailedTimesheet => "Detaylı puantaj",
        ReportKind.PaymentSummary => "Ödeme özeti",
        ReportKind.WorkDates => "Çalışma tarihleri (kişi bazında)",
        _ => kind.ToString()
    };

    public static string LeaveReason(Core.Enums.LeaveReason reason) => reason switch
    {
        Core.Enums.LeaveReason.Personal => "Kişisel mazeret",
        Core.Enums.LeaveReason.Health => "Sağlık",
        Core.Enums.LeaveReason.Family => "Ailevi",
        Core.Enums.LeaveReason.Official => "Resmî işlem",
        Core.Enums.LeaveReason.Exam => "Sınav",
        _ => "Diğer"
    };
}
