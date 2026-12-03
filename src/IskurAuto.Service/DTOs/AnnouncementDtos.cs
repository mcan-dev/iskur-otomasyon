using System.ComponentModel.DataAnnotations;
using IskurAuto.Core.Enums;

namespace IskurAuto.Service.DTOs;

public class AnnouncementDto
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public AnnouncementAudience Audience { get; set; }

    /// <summary>"Herkes", "Tüm öğrenciler", "Bilgisayar Mühendisliği · Kütüphane öğrencileri" gibi okunur hedef.</summary>
    public string TargetLabel { get; set; } = string.Empty;
    public List<int> DepartmentIds { get; set; } = new();
    public List<int> WorkUnitIds { get; set; } = new();
    public string CreatedByName { get; set; } = string.Empty;
    public DateTime PublishedAt { get; set; }
    public int RecipientCount { get; set; }
}

/// <summary>Yeni duyuru. Bölüm ve birim seçilmezse bütün fakülteye (seçilen kitleye) gider.</summary>
public class CreateAnnouncementRequest
{
    [Required(ErrorMessage = "Başlık zorunludur.")]
    [StringLength(150, ErrorMessage = "Başlık en fazla 150 karakter olabilir.")]
    public string Title { get; set; } = string.Empty;

    [Required(ErrorMessage = "Duyuru metni zorunludur.")]
    [StringLength(2000, ErrorMessage = "Duyuru metni en fazla 2000 karakter olabilir.")]
    public string Body { get; set; } = string.Empty;

    public AnnouncementAudience Audience { get; set; } = AnnouncementAudience.Everyone;

    public List<int> DepartmentIds { get; set; } = new();

    public List<int> WorkUnitIds { get; set; } = new();
}
