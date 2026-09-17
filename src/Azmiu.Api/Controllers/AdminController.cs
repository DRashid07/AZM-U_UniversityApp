using Azmiu.Api.Audit;
using Azmiu.Api.Auth;
using Azmiu.Shared.Dtos;
using Azmiu.Shared.Dtos.Admin;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Azmiu.Api.Controllers;

[ApiController]
[Route("api/admin")]
[Authorize(Roles = Roles.Admin)]
public class AdminController : ControllerBase
{
    private readonly IAuditService _audit;

    public AdminController(IAuditService audit) => _audit = audit;

    /// <summary>İdarəetmə əməliyyatlarının izi — yeniləri əvvəldə.</summary>
    [HttpGet("audit")]
    public async Task<ActionResult<PagedResult<AuditLogDto>>> GetAudit(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? action = null,
        CancellationToken ct = default) =>
        Ok(await _audit.QueryAsync(page, pageSize, action, ct));
}
