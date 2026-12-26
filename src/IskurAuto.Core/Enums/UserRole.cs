namespace IskurAuto.Core.Enums;

/// <summary>
/// Belgenin 2. bölümündeki dört temel kullanıcı rolü.
/// Her kullanıcı yalnızca kendi görev ve yetkileri kapsamında işlem yapabilir.
/// </summary>
public enum UserRole
{
    /// <summary>Dekanlık ve Fakülte Sekreteri: fakülte genelinde tüm kayıtlar (belge 2.1).</summary>
    FacultyAdmin = 1,

    /// <summary>Bölüm Başkanı: yalnızca kendi bölümündeki öğrenciler (belge 2.2).</summary>
    DepartmentHead = 2,

    /// <summary>Sorumlu personel Öğretim Elemanı: yalnızca kendisine atanmış öğrenciler (belge 2.3).</summary>
    Advisor = 3,

    /// <summary>Öğrenci: yalnızca kendi kişisel verileri (belge 2.4).</summary>
    Student = 4,

    /// <summary>
    /// Bölüm Başkan Yardımcısı: bölüm başkanıyla aynı kapsamda çalışır (kendi bölümü). Yetki denetiminde
    /// <see cref="DepartmentHead"/> sayılır; ayrı tutulması kimin hangi görevde olduğunu göstermek içindir.
    /// </summary>
    DeputyHead = 5
}

/// <summary>
/// Bir kişinin üstlenebildiği roller. Bölüm başkanı ve yardımcısı aynı zamanda öğretim elemanıdır:
/// tek hesapla girer, üst menüden rolünü değiştirir ve o rolün ekranlarını görür.
/// </summary>
public static class UserRoles
{
    public static IReadOnlyList<UserRole> AvailableFor(UserRole role) => role switch
    {
        UserRole.DepartmentHead => new[] { UserRole.DepartmentHead, UserRole.Advisor },
        UserRole.DeputyHead => new[] { UserRole.DeputyHead, UserRole.Advisor },
        _ => new[] { role }
    };

    /// <summary>Öğrencinin sorumlu personeli olabilir mi (öğretim elemanı görevi var mı)?</summary>
    public static bool CanAdvise(UserRole role) => AvailableFor(role).Contains(UserRole.Advisor);

    /// <summary>Yetki denetiminde kullanılan rol: başkan yardımcısı, bölüm başkanı yetkisiyle çalışır.</summary>
    public static UserRole Permission(UserRole role) => role == UserRole.DeputyHead ? UserRole.DepartmentHead : role;

    public static bool NeedsDepartment(UserRole role) => role is UserRole.DepartmentHead or UserRole.DeputyHead or UserRole.Advisor;
}
