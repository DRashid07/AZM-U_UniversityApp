using Azmiu.Api.Admin;
using Azmiu.Api.Audit;
using Azmiu.Api.Auth;
using Azmiu.Api.Common;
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
    private readonly ITeacherAdminService _teachers;

    public AdminController(IAuditService audit, ITeacherAdminService teachers)
    {
        _audit = audit;
        _teachers = teachers;
    }

    /// <summary>İdarəetmə əməliyyatlarının izi — yeniləri əvvəldə.</summary>
    [HttpGet("audit")]
    public async Task<ActionResult<PagedResult<AuditLogDto>>> GetAudit(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? action = null,
        CancellationToken ct = default) =>
        Ok(await _audit.QueryAsync(page, pageSize, action, ct));

    /// <summary>Müəllim hesabları — hər birinin neçə fənni olduğu ilə.</summary>
    [HttpGet("teachers")]
    public async Task<ActionResult<List<TeacherDto>>> GetTeachers(CancellationToken ct) =>
        Ok(await _teachers.GetTeachersAsync(ct));

    [HttpPost("teachers")]
    public async Task<ActionResult> CreateTeacher(CreateTeacherRequest request, CancellationToken ct) =>
        (await _teachers.CreateTeacherAsync(request, ct)).ToActionResult(this);

    [HttpPost("teachers/{id:guid}/invite")]
    public async Task<ActionResult> ResendInvite(Guid id, CancellationToken ct) =>
        (await _teachers.ResendInviteAsync(id, ct)).ToActionResult(this);

    [HttpDelete("teachers/{id:guid}")]
    public async Task<ActionResult> DeleteTeacher(Guid id, CancellationToken ct) =>
        (await _teachers.DeleteTeacherAsync(id, ct)).ToActionResult(this);
}
