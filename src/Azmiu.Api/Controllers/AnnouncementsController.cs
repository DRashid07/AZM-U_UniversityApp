using System.Security.Claims;
using Azmiu.Api.Announcements;
using Azmiu.Api.Auth;
using Azmiu.Api.Common;
using Azmiu.Api.Hosting;
using Azmiu.Api.Reports;
using Azmiu.Shared.Dtos;
using Azmiu.Shared.Dtos.Announcements;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.AspNetCore.RateLimiting;

namespace Azmiu.Api.Controllers;

[ApiController]
[Route("api/announcements")]
public class AnnouncementsController : ControllerBase
{
    private readonly IAnnouncementService _announcements;
    private readonly IOutputCacheStore _cache;

    public AnnouncementsController(IAnnouncementService announcements, IOutputCacheStore cache)
    {
        _announcements = announcements;
        _cache = cache;
    }

    private Guid? CurrentUserId =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

    private bool IsAdmin => User.IsInRole(Roles.Admin);

    [OutputCache(PolicyName = OutputCachePolicies.Announcements)]
    [HttpGet]
    public async Task<ActionResult<PagedResult<AnnouncementDto>>> List([FromQuery] AnnouncementListRequest request, CancellationToken ct) =>
        Ok(await _announcements.ListAsync(request, CurrentUserId, IsAdmin, ct));

    [OutputCache(PolicyName = OutputCachePolicies.Announcements)]
    [HttpGet("overview")]
    public async Task<ActionResult<AnnouncementOverviewDto>> Overview(CancellationToken ct) =>
        Ok(await _announcements.GetOverviewAsync(CurrentUserId, ct));

    [OutputCache(PolicyName = OutputCachePolicies.Announcements)]
    [HttpGet("{id:int}")]
    public async Task<ActionResult<AnnouncementDto>> Get(int id, CancellationToken ct)
    {
        var announcement = await _announcements.GetAsync(id, CurrentUserId, IsAdmin, ct);
        return announcement is null ? NotFound() : Ok(announcement);
    }

    /// <summary>Kanonik ünvan: /api/announcements/slug/payiz-semestrinin-cedveli.</summary>
    [OutputCache(PolicyName = OutputCachePolicies.Announcements)]
    [HttpGet("slug/{slug}")]
    public async Task<ActionResult<AnnouncementDto>> GetBySlug(string slug, CancellationToken ct)
    {
        var announcement = await _announcements.GetBySlugAsync(slug, CurrentUserId, IsAdmin, ct);
        return announcement is null ? NotFound() : Ok(announcement);
    }

    [Authorize]
    [EnableRateLimiting("social")]
    [HttpPost]
    public async Task<ActionResult> Create(CreateAnnouncementRequest request, CancellationToken ct)
    {
        if (CurrentUserId is not { } userId)
            return Unauthorized();

        return await EvictAfterAsync(await _announcements.CreateAsync(userId, IsAdmin, User.IsInRole(Roles.Teacher), request, ct), ct);
    }

    [Authorize]
    [HttpPut("{id:int}")]
    public async Task<ActionResult> Update(int id, CreateAnnouncementRequest request, CancellationToken ct)
    {
        if (CurrentUserId is not { } userId)
            return Unauthorized();

        return await EvictAfterAsync(await _announcements.UpdateAsync(id, userId, IsAdmin, request, ct), ct);
    }

    /// <summary>Qaydanı pozan elan barədə adminə şikayət (bir istifadəçi — bir elana bir dəfə).</summary>
    [Authorize]
    [EnableRateLimiting("social")]
    [HttpPost("{id:int}/report")]
    public async Task<ActionResult> Report(int id, CreateReportRequest request, [FromServices] IReportService reports, CancellationToken ct)
    {
        if (CurrentUserId is not { } userId)
            return Unauthorized();

        return (await reports.CreateAsync(userId, id, request, ct)).ToActionResult(this);
    }

    [Authorize]
    [HttpDelete("{id:int}")]
    public async Task<ActionResult> Delete(int id, CancellationToken ct)
    {
        if (CurrentUserId is not { } userId)
            return Unauthorized();

        return await EvictAfterAsync(await _announcements.DeleteAsync(id, userId, IsAdmin, ct), ct);
    }

    [Authorize(Roles = Roles.Admin)]
    [HttpPost("{id:int}/pin")]
    public async Task<ActionResult> TogglePin(int id, CancellationToken ct) =>
        await EvictAfterAsync(await _announcements.TogglePinAsync(id, ct), ct);

    /// <summary>Elanın şəkli (multipart <c>file</c>): JPEG, PNG və ya WebP, ən çox 5 MB. Köhnə şəkil əvəz olunur.</summary>
    [Authorize]
    [EnableRateLimiting("social")]
    // Limitdən bir qədər böyük fayl servisə çatır və aydın «ən çox 5 MB» xətası alır; çox böyüyü isə oxunmadan kəsilir.
    [RequestSizeLimit(AnnouncementRules.ImageMaxBytes * 2)]
    [HttpPut("{id:int}/image")]
    public async Task<ActionResult> SetImage(int id, [FromForm] IFormFile? file, CancellationToken ct)
    {
        if (CurrentUserId is not { } userId)
            return Unauthorized();
        if (file is null)
            return BadRequest(new { error = "Şəkil seçilməyib." });

        await using var content = file.OpenReadStream();
        return await EvictAfterAsync(await _announcements.SetImageAsync(id, userId, IsAdmin,
            new Cloud.UploadPayload(file.FileName, file.Length, content), ct), ct);
    }

    [Authorize]
    [HttpDelete("{id:int}/image")]
    public async Task<ActionResult> RemoveImage(int id, CancellationToken ct)
    {
        if (CurrentUserId is not { } userId)
            return Unauthorized();

        return await EvictAfterAsync(await _announcements.RemoveImageAsync(id, userId, IsAdmin, ct), ct);
    }

    /// <summary>Şəklin özü. Açıq elanın şəkli hamıya açıqdır (link önizləməsi üçün də), müddəti bitmişinki — yalnız müəllifə.</summary>
    [HttpGet("{id:int}/image")]
    public async Task<ActionResult> GetImage(int id, CancellationToken ct)
    {
        var result = await _announcements.OpenImageAsync(id, CurrentUserId, IsAdmin, ct);
        if (!result.Succeeded)
            return result.ToActionResult(this);

        var image = result.Value!;
        Response.Headers.XContentTypeOptions = "nosniff";
        Response.Headers.CacheControl = image.IsPublic ? "public, max-age=3600" : "private, no-store";
        return File(image.Content, image.ContentType, enableRangeProcessing: false);
    }

    private async Task<ActionResult> EvictAfterAsync<T>(ServiceResult<T> result, CancellationToken ct)
    {
        if (result.Succeeded)
            await _cache.EvictByTagAsync(OutputCachePolicies.Announcements, ct);
        return result.ToActionResult(this);
    }
}
