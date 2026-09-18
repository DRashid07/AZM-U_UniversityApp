using System.Security.Claims;
using Azmiu.Api.Auth;
using Azmiu.Api.Cloud;
using Azmiu.Api.Common;
using Azmiu.Shared.Dtos.Cloud;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Azmiu.Api.Controllers;

/// <summary>
/// Tələbə buludu: fənlər, dərs materialları və sərbəst iş tapşırıqları.
/// Fayllar həmişə bu endpoint-lərdən keçir (birbaşa anbar linki verilmir), ona görə icazə hər endirmədə yoxlanılır.
/// </summary>
[ApiController]
[Route("api/cloud")]
[Authorize]
public class CloudController : ControllerBase
{
    private const long MaterialRequestLimit = CloudLimits.MaterialMaxBytes + 1024 * 1024;
    private const long SubmissionRequestLimit = CloudLimits.SubmissionMaxBytes + 1024 * 1024;

    private readonly ICloudService _cloud;

    public CloudController(ICloudService cloud) => _cloud = cloud;

    private Guid UserId => Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : Guid.Empty;

    /// <summary>Müəllim üçün öz fənləri, tələbə üçün qrupunun fənləri.</summary>
    [HttpGet("courses")]
    public async Task<ActionResult<List<CourseDto>>> GetCourses(CancellationToken ct) =>
        Ok(User.IsInRole(Roles.Teacher)
            ? await _cloud.GetTeacherCoursesAsync(UserId, ct)
            : await _cloud.GetStudentCoursesAsync(UserId, ct));

    [HttpGet("courses/{id:int}")]
    public async Task<ActionResult<CourseDetailDto>> GetCourse(int id, CancellationToken ct) =>
        (await _cloud.GetCourseAsync(UserId, id, ct)).ToActionResult(this);

    [Authorize(Roles = Roles.Teacher)]
    [HttpPost("courses")]
    public async Task<ActionResult> CreateCourse(CreateCourseRequest request, CancellationToken ct) =>
        (await _cloud.CreateCourseAsync(UserId, request, ct)).ToActionResult(this);

    [Authorize(Roles = Roles.Teacher)]
    [HttpPut("courses/{id:int}")]
    public async Task<ActionResult> UpdateCourse(int id, UpdateCourseRequest request, CancellationToken ct) =>
        (await _cloud.UpdateCourseAsync(UserId, id, request, ct)).ToActionResult(this);

    [Authorize(Roles = Roles.Teacher)]
    [HttpPut("materials/{id:int}")]
    public async Task<ActionResult> UpdateMaterial(int id, UpdateMaterialRequest request, CancellationToken ct) =>
        (await _cloud.UpdateMaterialAsync(UserId, id, request, ct)).ToActionResult(this);

    /// <summary>Başlıq, izah və son tarix — son tarixi uzatmaq buradandır.</summary>
    [Authorize(Roles = Roles.Teacher)]
    [HttpPut("assignments/{id:int}")]
    public async Task<ActionResult> UpdateAssignment(int id, CreateAssignmentRequest request, CancellationToken ct) =>
        (await _cloud.UpdateAssignmentAsync(UserId, id, request, ct)).ToActionResult(this);

    [Authorize(Roles = Roles.Teacher)]
    [HttpDelete("courses/{id:int}")]
    public async Task<ActionResult> DeleteCourse(int id, CancellationToken ct) =>
        (await _cloud.DeleteCourseAsync(UserId, id, ct)).ToActionResult(this);

    [Authorize(Roles = Roles.Teacher)]
    [EnableRateLimiting("social")]
    [RequestSizeLimit(MaterialRequestLimit)]
    [HttpPost("courses/{id:int}/materials")]
    public async Task<ActionResult> UploadMaterial(int id, [FromForm] IFormFile? file, [FromForm] string? title, CancellationToken ct)
    {
        if (file is null)
            return BadRequest(new { error = "Fayl seçilməyib." });

        await using var content = file.OpenReadStream();
        var payload = new UploadPayload(file.FileName, file.Length, content);
        return (await _cloud.AddMaterialAsync(UserId, id, title, payload, ct)).ToActionResult(this);
    }

    [Authorize(Roles = Roles.Teacher)]
    [HttpDelete("materials/{id:int}")]
    public async Task<ActionResult> DeleteMaterial(int id, CancellationToken ct) =>
        (await _cloud.DeleteMaterialAsync(UserId, id, ct)).ToActionResult(this);

    [HttpGet("materials/{id:int}/file")]
    public async Task<ActionResult> DownloadMaterial(int id, CancellationToken ct) =>
        Download(await _cloud.OpenMaterialAsync(UserId, id, ct));

    [Authorize(Roles = Roles.Teacher)]
    [HttpPost("courses/{id:int}/assignments")]
    public async Task<ActionResult> CreateAssignment(int id, CreateAssignmentRequest request, CancellationToken ct) =>
        (await _cloud.CreateAssignmentAsync(UserId, id, request, ct)).ToActionResult(this);

    [Authorize(Roles = Roles.Teacher)]
    [HttpDelete("assignments/{id:int}")]
    public async Task<ActionResult> DeleteAssignment(int id, CancellationToken ct) =>
        (await _cloud.DeleteAssignmentAsync(UserId, id, ct)).ToActionResult(this);

    [Authorize(Roles = Roles.Teacher)]
    [HttpGet("assignments/{id:int}/submissions")]
    public async Task<ActionResult<List<SubmissionDto>>> GetSubmissions(int id, CancellationToken ct) =>
        (await _cloud.GetSubmissionsAsync(UserId, id, ct)).ToActionResult(this);

    [Authorize(Roles = Roles.Student)]
    [EnableRateLimiting("social")]
    [RequestSizeLimit(SubmissionRequestLimit)]
    [HttpPost("assignments/{id:int}/submissions")]
    public async Task<ActionResult> Submit(int id, [FromForm] IFormFile? file, [FromForm] string? note, CancellationToken ct)
    {
        if (file is null)
            return BadRequest(new { error = "Fayl seçilməyib." });

        await using var content = file.OpenReadStream();
        var payload = new UploadPayload(file.FileName, file.Length, content);
        return (await _cloud.SubmitAsync(UserId, id, note, payload, ct)).ToActionResult(this);
    }

    [Authorize(Roles = Roles.Student)]
    [HttpDelete("submissions/{id:int}")]
    public async Task<ActionResult> WithdrawSubmission(int id, CancellationToken ct) =>
        (await _cloud.WithdrawSubmissionAsync(UserId, id, ct)).ToActionResult(this);

    [Authorize(Roles = Roles.Teacher)]
    [HttpPost("submissions/{id:int}/review")]
    public async Task<ActionResult> ReviewSubmission(int id, ReviewSubmissionRequest request, CancellationToken ct) =>
        (await _cloud.ReviewSubmissionAsync(UserId, id, request, ct)).ToActionResult(this);

    [HttpGet("submissions/{id:int}/file")]
    public async Task<ActionResult> DownloadSubmission(int id, CancellationToken ct) =>
        Download(await _cloud.OpenSubmissionAsync(UserId, id, ct));

    private ActionResult Download(ServiceResult<FileDownload> result)
    {
        if (!result.Succeeded)
            return result.ToActionResult(this);

        var download = result.Value!;
        Response.Headers.XContentTypeOptions = "nosniff";
        // Sənəd brauzerdə açılmasın deyə həmişə fayl kimi verilir (PDF-in içindəki linklər portal domenində işləməsin).
        return File(download.Content, download.ContentType, download.FileName, enableRangeProcessing: false);
    }
}
