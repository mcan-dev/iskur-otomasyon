using System.ComponentModel.DataAnnotations;

namespace IskurAuto.Service.DTOs;

/// <summary>Fakülte dışı birimin aylık imza çizelgesi. Yalnızca hafta içi günler yer alır.</summary>
public class SignatureSheetDto
{
    public int WorkUnitId { get; set; }
    public string WorkUnitName { get; set; } = string.Empty;
    public int Year { get; set; }
    public int Month { get; set; }
    public List<SignatureDayDto> Days { get; set; } = new();
    public List<SignatureStudentDto> Students { get; set; } = new();

    /// <summary>Bu birimde olup o ay için planını göndermemiş öğrenciler; çizelgede yer almazlar.</summary>
    public List<string> WithoutPlan { get; set; } = new();
}

public class SignatureDayDto
{
    public DateOnly Date { get; set; }
    public string Weekday { get; set; } = string.Empty;
}

public class SignatureStudentDto
{
    public int StudentId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string StudentNumber { get; set; } = string.Empty;
    public string DepartmentName { get; set; } = string.Empty;

    /// <summary>Günlerle aynı sırada: Work (imzalanır), Signed (imzası işlenmiş), Leave (izinli), Off (çalışma günü değil).</summary>
    public List<string> Cells { get; set; } = new();
}

public class SaveSignaturesRequest
{
    [Range(2000, 2100)]
    public int Year { get; set; }

    [Range(1, 12)]
    public int Month { get; set; }

    /// <summary>Yalnızca değişen hücreler.</summary>
    [Required, MinLength(1), MaxLength(5000)]
    public List<SignatureChangeDto> Changes { get; set; } = new();
}

public class SignatureChangeDto
{
    public int StudentId { get; set; }
    public DateOnly Date { get; set; }
    public bool Signed { get; set; }
}
