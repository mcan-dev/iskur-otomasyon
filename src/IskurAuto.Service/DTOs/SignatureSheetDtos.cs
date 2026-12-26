namespace IskurAuto.Service.DTOs;

/// <summary>Fakülte dışı birimin o ayki öğrencileri. Çalışma günleri öğrencinin gönderdiği plandan gelir.</summary>
public class SignatureSheetDto
{
    public int WorkUnitId { get; set; }
    public string WorkUnitName { get; set; } = string.Empty;
    public int Year { get; set; }
    public int Month { get; set; }
    public List<SignatureStudentDto> Students { get; set; } = new();

    /// <summary>İmzalar işlenince devam kaydı değişecek gün sayısı (bugüne kadar olan günler).</summary>
    public int PendingDays { get; set; }
}

public class SignatureStudentDto
{
    public int StudentId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string StudentNumber { get; set; } = string.Empty;
    public string DepartmentName { get; set; } = string.Empty;

    /// <summary>Bu ay için gönderilmiş planı var mı? Yoksa imza listesinde yer almaz.</summary>
    public bool HasPlan { get; set; }

    /// <summary>Planlanan çalışma günü (izinli günler hariç).</summary>
    public int WorkDays { get; set; }
    public int LeaveDays { get; set; }

    /// <summary>Devam kaydına işlenmiş gün.</summary>
    public int RecordedDays { get; set; }
}
