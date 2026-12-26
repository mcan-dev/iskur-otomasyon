using System.ComponentModel.DataAnnotations;

namespace IskurAuto.Service.DTOs;

/// <summary>Yerleştirme listesinin bir satırı; önizlemede düzeltilip geri gönderilebilir.</summary>
public class StudentImportRowDto
{
    /// <summary>Kaynak dosyadaki satır numarası.</summary>
    public int RowNumber { get; set; }

    [StringLength(200)]
    public string FullName { get; set; } = string.Empty;

    [StringLength(20)]
    public string StudentNumber { get; set; } = string.Empty;

    /// <summary>Dosyadaki özgün bölüm metni.</summary>
    [StringLength(200)]
    public string DepartmentText { get; set; } = string.Empty;

    public int? DepartmentId { get; set; }

    public bool IsEveningEducation { get; set; }

    [StringLength(20)]
    public string? NationalId { get; set; }

    [StringLength(30)]
    public string? PhoneNumber { get; set; }

    /// <summary>Önceki dönemlerden hesabı var: hesabı korunur, bu dönem için yeni kayıt açılır.</summary>
    public bool IsReturning { get; set; }

    /// <summary>Boşsa satır eklenmeye hazırdır.</summary>
    public List<string> Problems { get; set; } = new();
}

public class StudentImportPreviewDto
{
    public List<StudentImportRowDto> Rows { get; set; } = new();
    public int Ready { get; set; }
    public int WithProblems { get; set; }
}

public class StudentImportRequest
{
    [Required, MinLength(1), MaxLength(3000)]
    public List<StudentImportRowDto> Rows { get; set; } = new();

    /// <summary>true: henüz açılmamış yeni dönem için denetlenir (etkin dönemin kayıtlarına bakılmaz).</summary>
    public bool ForNewTerm { get; set; }
}

public class StudentImportResultDto
{
    public int Created { get; set; }
    public int Returning { get; set; }

    /// <summary>Eklenemeyen satırlar, nedenleriyle.</summary>
    public List<StudentImportRowDto> Skipped { get; set; } = new();

    /// <summary>Yeni hesapların ilk giriş şifreleri (Excel). Yalnızca bu yanıtta verilir, sistemde düz metin saklanmaz.</summary>
    public byte[]? AccountsFile { get; set; }
}
