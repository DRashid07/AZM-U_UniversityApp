using System.Security.Claims;
using Azmiu.Api.Auth;
using Azmiu.Api.Common;
using Azmiu.Api.Profile;
using Azmiu.Shared.Dtos.Auth;
using Azmiu.Shared.Dtos.Profile;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Azmiu.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[EnableRateLimiting("auth")]
public class AuthController : ControllerBase
{
    private readonly IAuthService _auth;

    public AuthController(IAuthService auth) => _auth = auth;

    private string? Ip => HttpContext.Connection.RemoteIpAddress?.ToString();

    private Guid? CurrentUserId =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

    [AllowAnonymous]
    [HttpPost("register")]
    public async Task<IActionResult> Register(RegisterRequest request, CancellationToken ct)
    {
        var result = await _auth.RegisterAsync(request, Ip, ct);
        return result.Succeeded
            ? Ok()
            : BadRequest(new { error = result.Error, errors = result.Errors });
    }

    [AllowAnonymous]
    [HttpPost("confirm-email")]
    public async Task<IActionResult> ConfirmEmail(ConfirmEmailRequest request, CancellationToken ct)
    {
        var result = await _auth.ConfirmEmailAsync(request.UserId, request.Token, ct);
        return result.Succeeded ? Ok() : BadRequest(new { error = result.Error });
    }

    /// <summary>E-poçt qeydiyyatda olub-olmamasından asılı olmayaraq həmişə 200 qaytarır.</summary>
    [AllowAnonymous]
    [HttpPost("forgot-password")]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordRequest request, CancellationToken ct)
    {
        await _auth.ForgotPasswordAsync(request.Email, ct);
        return Ok();
    }

    [AllowAnonymous]
    [HttpPost("reset-password")]
    public async Task<IActionResult> ResetPassword(ResetPasswordRequest request, CancellationToken ct)
    {
        var result = await _auth.ResetPasswordAsync(request, Ip, ct);
        return result.Succeeded ? Ok() : BadRequest(new { error = result.Error, errors = result.Errors });
    }

    [AllowAnonymous]
    [HttpPost("login")]
    public async Task<ActionResult<AuthResponse>> Login(LoginRequest request, CancellationToken ct)
    {
        var result = await _auth.LoginAsync(request, Ip, ct);
        return result.Succeeded ? Ok(result.Response) : Unauthorized(new { error = result.Error });
    }

    /// <summary>Girişin ikinci addımı: login cavabındakı ara token + autentifikator və ya ehtiyat kod.</summary>
    [AllowAnonymous]
    [HttpPost("login-2fa")]
    public async Task<ActionResult<AuthResponse>> LoginTwoFactor(LoginTwoFactorRequest request, CancellationToken ct)
    {
        var result = await _auth.LoginTwoFactorAsync(request.TwoFactorToken, request.Code, Ip, ct);
        return result.Succeeded ? Ok(result.Response) : Unauthorized(new { error = result.Error });
    }

    [Authorize]
    [HttpGet("2fa/status")]
    public async Task<ActionResult<TwoFactorStatusResponse>> TwoFactorStatus(CancellationToken ct)
    {
        if (CurrentUserId is not { } id)
            return Unauthorized();

        var status = await _auth.GetTwoFactorStatusAsync(id, ct);
        return status is null ? Unauthorized() : Ok(status);
    }

    [Authorize]
    [HttpGet("2fa/setup")]
    public async Task<ActionResult<TwoFactorSetupResponse>> TwoFactorSetup(CancellationToken ct)
    {
        if (CurrentUserId is not { } id)
            return Unauthorized();

        var setup = await _auth.GetTwoFactorSetupAsync(id, ct);
        return setup is null
            ? Conflict(new { error = "İki mərhələli doğrulama artıq aktivdir." })
            : Ok(setup);
    }

    [Authorize]
    [HttpPost("2fa/enable")]
    public async Task<ActionResult<RecoveryCodesResponse>> TwoFactorEnable(TwoFactorCodeRequest request, CancellationToken ct)
    {
        if (CurrentUserId is not { } id)
            return Unauthorized();

        var result = await _auth.EnableTwoFactorAsync(id, request.Code, ct);
        return result.Succeeded
            ? Ok(new RecoveryCodesResponse { Codes = result.RecoveryCodes.ToList() })
            : BadRequest(new { error = result.Error });
    }

    [Authorize]
    [HttpPost("2fa/disable")]
    public async Task<IActionResult> TwoFactorDisable(TwoFactorCodeRequest request, CancellationToken ct)
    {
        if (CurrentUserId is not { } id)
            return Unauthorized();

        var result = await _auth.DisableTwoFactorAsync(id, request.Code, Ip, ct);
        return result.Succeeded ? NoContent() : BadRequest(new { error = result.Error });
    }

    [Authorize]
    [HttpPost("2fa/recovery-codes")]
    public async Task<ActionResult<RecoveryCodesResponse>> TwoFactorRecoveryCodes(TwoFactorCodeRequest request, CancellationToken ct)
    {
        if (CurrentUserId is not { } id)
            return Unauthorized();

        var result = await _auth.RegenerateRecoveryCodesAsync(id, request.Code, ct);
        return result.Succeeded
            ? Ok(new RecoveryCodesResponse { Codes = result.RecoveryCodes.ToList() })
            : BadRequest(new { error = result.Error });
    }

    [AllowAnonymous]
    [HttpPost("refresh")]
    public async Task<ActionResult<AuthResponse>> Refresh(RefreshRequest request, CancellationToken ct)
    {
        var result = await _auth.RefreshAsync(request.RefreshToken, Ip, ct);
        return result.Succeeded ? Ok(result.Response) : Unauthorized(new { error = result.Error });
    }

    [AllowAnonymous]
    [HttpPost("logout")]
    public async Task<IActionResult> Logout(RefreshRequest request, CancellationToken ct)
    {
        await _auth.LogoutAsync(request.RefreshToken, Ip, ct);
        return NoContent();
    }

    [Authorize]
    [HttpGet("me")]
    public async Task<ActionResult<UserDto>> Me(CancellationToken ct)
    {
        if (CurrentUserId is not { } id)
            return Unauthorized();

        var me = await _auth.GetMeAsync(id, ct);
        return me is null ? Unauthorized() : Ok(me);
    }

    /// <summary>Yeni e-poçta gedən linkdən — link başqa brauzerdə açıla bilər, giriş tələb olunmur.</summary>
    [AllowAnonymous]
    [HttpPost("confirm-email-change")]
    public async Task<ActionResult> ConfirmEmailChange(ConfirmEmailChangeRequest request, [FromServices] IProfileService profile, CancellationToken ct) =>
        (await profile.ConfirmEmailChangeAsync(request, Ip, ct)).ToActionResult(this);

    [Authorize(Roles = Roles.Student)]
    [HttpPut("me/group")]
    public async Task<ActionResult> ChooseGroup(ChooseGroupRequest request, CancellationToken ct)
    {
        if (CurrentUserId is not { } id)
            return Unauthorized();

        return (await _auth.ChooseGroupAsync(id, request.GroupId, ct)).ToActionResult(this);
    }
}
