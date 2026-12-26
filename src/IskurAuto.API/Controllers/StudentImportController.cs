using IskurAuto.Core.Constants;
using IskurAuto.Service.DTOs;
using IskurAuto.Service.Import;
using IskurAuto.Service.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace IskurAuto.API.Controllers;

/// <summary>İŞKUR yerleştirme listesinden toplu öğrenci ekleme (yalnızca fakülte sekreteri).</summary>
[ApiController]
[Route("api/students/import")]
[Produces("application/json")]
[Authorize(Roles = AppRoles.FacultyAdmin)]
public class StudentImportController : ControllerBase
{
    private readonly IStudentImportService _import;

    public StudentImportController(IStudentImportService import) => _import = import;

    /// <summary>Excel/CSV listeyi okur, satırları denetler; kaydetmez. <c>newTerm=true</c>: açılacak yeni dönem için.</summary>
    [HttpPost("preview")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(SpreadsheetReader.MaxFileBytes + 64 * 1024)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<StudentImportPreviewDto>> Preview(IFormFile file, [FromQuery] bool newTerm, CancellationToken ct)
    {
        using var buffer = new MemoryStream();
        await file.CopyToAsync(buffer, ct);
        return Ok(await _import.PreviewAsync(buffer.ToArray(), file.FileName, newTerm, ct));
    }

    /// <summary>Ekranda düzeltilen satırları yeniden denetler; kaydetmez.</summary>
    [HttpPost("check")]
    public async Task<ActionResult<StudentImportPreviewDto>> Check([FromBody] StudentImportRequest request, CancellationToken ct)
        => Ok(await _import.CheckAsync(request, ct));

    /// <summary>Sorunsuz satırları etkin döneme ekler. Yeni hesapların ilk şifreleri yalnızca bu yanıttaki Excel dosyasındadır.</summary>
    [HttpPost]
    [ProducesResponseType(typeof(StudentImportResultDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<StudentImportResultDto>> Import([FromBody] StudentImportRequest request, CancellationToken ct)
        => StatusCode(StatusCodes.Status201Created, await _import.ImportAsync(request, ct));
}

/// <summary>Fakülte dışı birimlerin aylık imza çizelgesi (yalnızca fakülte sekreteri).</summary>
[ApiController]
[Route("api/signature-sheets")]
[Produces("application/json")]
[Authorize(Roles = AppRoles.FacultyAdmin)]
public class SignatureSheetsController : ControllerBase
{
    private readonly ISignatureSheetService _sheets;

    public SignatureSheetsController(ISignatureSheetService sheets) => _sheets = sheets;

    [HttpGet("{workUnitId:int}")]
    public async Task<ActionResult<SignatureSheetDto>> Get(int workUnitId, [FromQuery] int year, [FromQuery] int month, CancellationToken ct)
        => Ok(await _sheets.GetAsync(workUnitId, year, month, ct));

    /// <summary>İmzalatılacak Excel: çalışma günleri boş, çalışılmayan günler taralı.</summary>
    [HttpGet("{workUnitId:int}/export")]
    [Produces("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet")]
    public async Task<IActionResult> Export(int workUnitId, [FromQuery] int year, [FromQuery] int month, CancellationToken ct)
    {
        var file = await _sheets.ExportAsync(workUnitId, year, month, ct);
        return File(file.Content, file.ContentType, file.FileName);
    }

    /// <summary>İmzalı çizelge dönünce geçmiş çalışma günlerini devam kaydına işler; izinli ve devamsız günler atlanır.</summary>
    [HttpPost("{workUnitId:int}/record")]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<SignatureSheetDto>> Record(int workUnitId, [FromQuery] int year, [FromQuery] int month, CancellationToken ct)
        => Ok(await _sheets.RecordAsync(workUnitId, year, month, ct));
}
