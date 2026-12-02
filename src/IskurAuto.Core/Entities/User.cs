using IskurAuto.Core.Enums;

namespace IskurAuto.Core.Entities;

/// <summary>
/// Sisteme giriş yapabilen tüm kişiler (personel ve öğrenciler).
/// Öğrenciye özgü bilgiler (TC, IBAN...) burada değil <see cref="StudentProfile"/> içindedir:
/// böylece kimlik doğrulama verisi ile kişisel veri birbirinden ayrılır (KVKK: veri minimizasyonu).
/// </summary>
public class User : BaseEntity
{
    public string FullName { get; set; } = string.Empty;

    /// <summary>
    /// Küçük harfe normalize edilmiş e-posta, benzersiz. Öğrenciler üniversite öğrenci e-postasıyla giriş yapar.
    /// </summary>
    public string Email { get; set; } = string.Empty;

    /// <summary>
    /// Personel sicil numarası (benzersiz). Personel (sekreter, birim sorumlusu, sorumlu personel) bununla giriş yapar.
    /// Öğrencilerde boştur.
    /// </summary>
    public string? RegistryNumber { get; set; }

    public string? PhoneNumber { get; set; }

    /// <summary>
    /// PBKDF2 ile üretilmiş parola özeti; açık metin saklanmaz. Öğrencide bu, bilgi işlemden gelen OBİS şifresinin özetidir.
    /// </summary>
    public string PasswordHash { get; set; } = string.Empty;

    public UserRole Role { get; set; }

    /// <summary>
    /// Birim Sorumlusu ve Sorumlu personel için zorunlu (yetki sınırı). Fakülte yönetimi için null.
    /// Öğrencinin bölümü <see cref="StudentProfile.DepartmentId"/> alanındadır; aynı bilgiyi iki yerde
    /// tutmayarak tutarsızlık riskini baştan engelliyoruz.
    /// </summary>
    public int? DepartmentId { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTime? LastLoginAt { get; set; }

    // Navigation
    public Department? Department { get; set; }
    /// <summary>Öğrencinin dönem başına bir profili olur (her yıl yeni kayıt).</summary>
    public ICollection<StudentProfile> StudentProfiles { get; set; } = new List<StudentProfile>();
}
