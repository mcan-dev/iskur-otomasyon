namespace IskurAuto.Core.Entities;

/// <summary>
/// Öğrencinin çalıştığı birim (örn. "Bilgisayar Laboratuvarı", "Dekanlık Ofisi").
/// Bölümden ayrı bir kavramdır: öğrenci kendi bölümünden farklı bir birimde çalışabilir.
/// </summary>
public class WorkUnit : BaseEntity
{
    public string Name { get; set; } = string.Empty;

    public string? Description { get; set; }

    /// <summary>Fakülte dışındaki birim (ör. Bilgi İşlem): devam karekodla değil, aylık imza çizelgesiyle izlenir.</summary>
    public bool IsExternal { get; set; }

    public bool IsActive { get; set; } = true;
}
