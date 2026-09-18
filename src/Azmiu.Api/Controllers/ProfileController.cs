using System.Security.Claims;
using Azmiu.Api.Common;
using Azmiu.Api.Profile;
using Azmiu.Shared.Dtos.Auth;
using Azmiu.Shared.Dtos.Profile;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Azmiu.Api.Controllers;

[ApiController]
[Route("api/profile")]
[Authorize]
public class ProfileController : ControllerBase
{
    private readonly IProfileService _profile;

    public ProfileController(IProfileService profile) => _profile = profile;

    private Guid UserId => Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : Guid.Empty;

    private string? Ip => HttpContext.Connection.RemoteIpAddress?.ToString();

    [HttpGet]
    public async Task<ActionResult<ProfileDto>> Get(CancellationToken ct)
    {
        var profile = await _profile.GetAsync(UserId, ct);
        return profile is null ? NotFound(new { error = "Hesab tapılmadı." }) : Ok(profile);
    }

    [HttpPut]
    public async Task<ActionResult> Update(UpdateProfileRequest request, CancellationToken ct) =>
        (await _profile.UpdateAsync(UserId, request, ct)).ToActionResult(this);

    /// <summary>Uğurda cari sessiya üçün yeni tokenlər qaytarılır — qalan sessiyalar bağlanır.</summary>
    [EnableRateLimiting("auth")]
    [HttpPost("password")]
    public async Task<ActionResult<AuthResponse>> ChangePassword(ChangePasswordRequest request, CancellationToken ct) =>
        (await _profile.ChangePasswordAsync(UserId, request, Ip, ct)).ToActionResult(this);

    [EnableRateLimiting("auth")]
    [HttpPost("email")]
    public async Task<ActionResult> ChangeEmail(ChangeEmailRequest request, CancellationToken ct) =>
        (await _profile.RequestEmailChangeAsync(UserId, request, ct)).ToActionResult(this);

    [EnableRateLimiting("auth")]
    [HttpDelete]
    public async Task<ActionResult> Delete([FromBody] DeleteAccountRequest request, CancellationToken ct) =>
        (await _profile.DeleteAccountAsync(UserId, request, ct)).ToActionResult(this);

    [HttpPost("group-request")]
    public async Task<ActionResult<GroupChangeRequestDto>> RequestGroupChange(CreateGroupChangeRequest request, CancellationToken ct) =>
        (await _profile.RequestGroupChangeAsync(UserId, request, ct)).ToActionResult(this);

    [HttpDelete("group-request")]
    public async Task<ActionResult> CancelGroupChange(CancellationToken ct) =>
        (await _profile.CancelGroupChangeAsync(UserId, ct)).ToActionResult(this);
}
