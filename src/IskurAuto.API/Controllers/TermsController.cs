using IskurAuto.Core.Constants;
using IskurAuto.Service.DTOs;
using IskurAuto.Service.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace IskurAuto.API.Controllers;

/// <summary>
/// Program dönemleri (yıllar). Personel geçmiş bir dönemi <c>X-Donem</c> başlığıyla seçerek görüntüler;
/// geçmiş dönemde değişiklik yapılamaz (403).
/// </summary>
[ApiController]
[Route("api/terms")]
[Produces("application/json")]
[Authorize(Roles = AppRoles.FacultyAdmin + "," + AppRoles.DepartmentHead + "," + AppRoles.Advisor + "," + AppRoles.Student)]
public class TermsController : ControllerBase
{
    private readonly IProgramTermService _terms;

    public TermsController(IProgramTermService terms) => _terms = terms;

    /// <summary>Tüm dönemler, yeniden eskiye (öğrenci: yalnızca kayıtlı olduğu dönemler). Etkin dönem <c>isActive=true</c>.</summary>
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ProgramTermDto>>> List(CancellationToken ct)
        => Ok(await _terms.ListAsync(ct));

    /// <summary>Yeni dönemi başlatır; önceki dönem arşive geçer. Personel ve bölümler aynen kalır.</summary>
    [HttpPost]
    [Authorize(Roles = AppRoles.FacultyAdmin)]
    [ProducesResponseType(typeof(ProgramTermDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ProgramTermDto>> Start([FromBody] StartTermRequest request, CancellationToken ct)
        => StatusCode(StatusCodes.Status201Created, await _terms.StartNewAsync(request, ct));

    /// <summary>Etkin dönemin adını ve tarihlerini düzeltir.</summary>
    [HttpPut("active")]
    [Authorize(Roles = AppRoles.FacultyAdmin)]
    public async Task<ActionResult<ProgramTermDto>> UpdateActive([FromBody] UpdateTermRequest request, CancellationToken ct)
        => Ok(await _terms.UpdateActiveAsync(request, ct));
}
