using IskurAuto.Core.Interfaces;
using IskurAuto.Service.Abstractions;

namespace IskurAuto.API.Infrastructure;

/// <summary>
/// İsteğin görüntülediği program dönemi. Personel üst çubuktan dönem seçer; seçim her istekte
/// <c>X-Donem</c> başlığıyla gelir. Öğrenci de geçmiş dönemini seçebilir; yalnızca kendi kayıtlarını görür.
/// Kimliği doğrulanmamış istekler her zaman etkin dönemdedir.
/// </summary>
public sealed class HttpTermContext : ITermContext
{
    public const string HeaderName = "X-Donem";

    public HttpTermContext(IHttpContextAccessor accessor, ICurrentUser current)
    {
        var header = accessor.HttpContext?.Request.Headers[HeaderName].ToString();
        if (current.IsAuthenticated && current.Role is not null
            && int.TryParse(header, out var termId) && termId > 0)
            SelectedTermId = termId;
    }

    public int? SelectedTermId { get; }
}
