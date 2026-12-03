using IskurAuto.Core.Constants;
using IskurAuto.Service.DTOs;
using IskurAuto.Service.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace IskurAuto.API.Controllers;

/// <summary>Duyurular: fakülte sekreteri yayımlar; alıcılar kendi duyurularını görür.</summary>
[ApiController]
[Route("api/announcements")]
[Produces("application/json")]
[Authorize]
public class AnnouncementsController : ControllerBase
{
    private readonly IAnnouncementService _announcements;

    public AnnouncementsController(IAnnouncementService announcements) => _announcements = announcements;

    /// <summary>Seçili dönemde yayımlanan duyurular.</summary>
    [HttpGet]
    [Authorize(Roles = AppRoles.FacultyAdmin)]
    public async Task<ActionResult<IReadOnlyList<AnnouncementDto>>> List(CancellationToken ct)
        => Ok(await _announcements.ListAsync(ct));

    /// <summary>Bana ulaşan duyurular.</summary>
    [HttpGet("me")]
    public async Task<ActionResult<IReadOnlyList<AnnouncementDto>>> Mine(CancellationToken ct)
        => Ok(await _announcements.ListMineAsync(ct));

    /// <summary>Duyuru yayımlar: kitle (herkes / öğrenciler / personel), isteğe bağlı bölüm ve çalışma birimleri.</summary>
    [HttpPost]
    [Authorize(Roles = AppRoles.FacultyAdmin)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<AnnouncementDto>> Publish([FromBody] CreateAnnouncementRequest request, CancellationToken ct)
        => StatusCode(StatusCodes.Status201Created, await _announcements.PublishAsync(request, ct));
}
