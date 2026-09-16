using System.Security.Claims;
using Azmiu.Api.Announcements;
using Azmiu.Api.Auth;
using Azmiu.Api.Common;
using Azmiu.Shared.Dtos;
using Azmiu.Shared.Dtos.Announcements;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Azmiu.Api.Controllers;

[ApiController]
[Route("api/announcements")]
public class AnnouncementsController : ControllerBase
{
    private readonly IAnnouncementService _announcements;

    public AnnouncementsController(IAnnouncementService announcements) => _announcements = announcements;

    private Guid? CurrentUserId =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

    private bool IsAdmin => User.IsInRole(Roles.Admin);

    [HttpGet]
    public async Task<ActionResult<PagedResult<AnnouncementDto>>> List([FromQuery] AnnouncementListRequest request, CancellationToken ct) =>
        Ok(await _announcements.ListAsync(request, CurrentUserId, IsAdmin, ct));

    [HttpGet("overview")]
    public async Task<ActionResult<AnnouncementOverviewDto>> Overview(CancellationToken ct) =>
        Ok(await _announcements.GetOverviewAsync(CurrentUserId, ct));

    [HttpGet("{id:int}")]
    public async Task<ActionResult<AnnouncementDto>> Get(int id, CancellationToken ct)
    {
        var announcement = await _announcements.GetAsync(id, CurrentUserId, IsAdmin, ct);
        return announcement is null ? NotFound() : Ok(announcement);
    }

    [Authorize]
    [EnableRateLimiting("social")]
    [HttpPost]
    public async Task<ActionResult> Create(CreateAnnouncementRequest request, CancellationToken ct)
    {
        if (CurrentUserId is not { } userId)
            return Unauthorized();

        return (await _announcements.CreateAsync(userId, IsAdmin, request, ct)).ToActionResult(this);
    }

    [Authorize]
    [HttpDelete("{id:int}")]
    public async Task<ActionResult> Delete(int id, CancellationToken ct)
    {
        if (CurrentUserId is not { } userId)
            return Unauthorized();

        return (await _announcements.DeleteAsync(id, userId, IsAdmin, ct)).ToActionResult(this);
    }

    [Authorize(Roles = Roles.Admin)]
    [HttpPost("{id:int}/pin")]
    public async Task<ActionResult> TogglePin(int id, CancellationToken ct) =>
        (await _announcements.TogglePinAsync(id, ct)).ToActionResult(this);
}
