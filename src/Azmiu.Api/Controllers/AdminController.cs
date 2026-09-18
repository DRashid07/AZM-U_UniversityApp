using System.Security.Claims;
using Azmiu.Api.Admin;
using Azmiu.Api.Audit;
using Azmiu.Api.Auth;
using Azmiu.Api.Common;
using Azmiu.Api.Reports;
using Azmiu.Shared.Dtos;
using Azmiu.Shared.Dtos.Admin;
using Azmiu.Shared.Dtos.Announcements;
using Azmiu.Shared.Dtos.Profile;
using Azmiu.Shared.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OutputCaching;

namespace Azmiu.Api.Controllers;

[ApiController]
[Route("api/admin")]
[Authorize(Roles = Roles.Admin)]
public class AdminController : ControllerBase
{
    private readonly IAuditService _audit;
    private readonly ITeacherAdminService _teachers;
    private readonly IUserAdminService _users;
    private readonly IReportService _reports;
    private readonly IOutputCacheStore _cache;

    public AdminController(IAuditService audit, ITeacherAdminService teachers, IUserAdminService users, IReportService reports, IOutputCacheStore cache)
    {
        _audit = audit;
        _teachers = teachers;
        _users = users;
        _reports = reports;
        _cache = cache;
    }

    private Guid AdminId => Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : Guid.Empty;

    /// <summary>İdarəetmə əməliyyatlarının izi — yeniləri əvvəldə.</summary>
    [HttpGet("audit")]
    public async Task<ActionResult<PagedResult<AuditLogDto>>> GetAudit(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? action = null,
        CancellationToken ct = default) =>
        Ok(await _audit.QueryAsync(page, pageSize, action, ct));

    /// <summary>Panel nişanları: təsdiq gözləyən hesablar, qrup sorğuları, açıq şikayətlər.</summary>
    [HttpGet("overview")]
    public async Task<ActionResult<AdminOverviewDto>> GetOverview(CancellationToken ct) =>
        Ok(await _users.GetOverviewAsync(ct));

    // --- Müəllimlər ---------------------------------------------------------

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

    // --- İstifadəçilər ------------------------------------------------------

    [HttpGet("users")]
    public async Task<ActionResult<PagedResult<AdminUserDto>>> GetUsers([FromQuery] AdminUserQuery query, CancellationToken ct) =>
        Ok(await _users.ListAsync(query, ct));

    [HttpPost("users/approve")]
    public async Task<ActionResult> ApproveUsers(ApproveUsersRequest request, CancellationToken ct) =>
        (await _users.ApproveAsync(request.UserIds, ct)).ToActionResult(this);

    [HttpPost("users/{id:guid}/reject")]
    public async Task<ActionResult> RejectUser(Guid id, AdminNoteRequest request, CancellationToken ct) =>
        (await _users.RejectAsync(id, request.Note, ct)).ToActionResult(this);

    [HttpPost("users/{id:guid}/block")]
    public async Task<ActionResult> BlockUser(Guid id, BlockUserRequest request, CancellationToken ct) =>
        (await _users.BlockAsync(AdminId, id, request.Reason, ct)).ToActionResult(this);

    [HttpPost("users/{id:guid}/unblock")]
    public async Task<ActionResult> UnblockUser(Guid id, CancellationToken ct) =>
        (await _users.UnblockAsync(id, ct)).ToActionResult(this);

    [HttpPut("users/{id:guid}/group")]
    public async Task<ActionResult> SetUserGroup(Guid id, SetUserGroupRequest request, CancellationToken ct) =>
        (await _users.SetGroupAsync(id, request.GroupId, ct)).ToActionResult(this);

    [HttpPost("users/{id:guid}/admin")]
    public async Task<ActionResult> GrantAdmin(Guid id, CancellationToken ct) =>
        (await _users.GrantAdminAsync(id, ct)).ToActionResult(this);

    [HttpDelete("users/{id:guid}/admin")]
    public async Task<ActionResult> RevokeAdmin(Guid id, CancellationToken ct) =>
        (await _users.RevokeAdminAsync(AdminId, id, ct)).ToActionResult(this);

    // --- Qrup dəyişmə sorğuları --------------------------------------------

    [HttpGet("group-requests")]
    public async Task<ActionResult<List<GroupChangeRequestDto>>> GetGroupRequests([FromQuery] RequestStatus? status, CancellationToken ct) =>
        Ok(await _users.GetGroupRequestsAsync(status, ct));

    [HttpPost("group-requests/{id:int}/approve")]
    public async Task<ActionResult> ApproveGroupRequest(int id, CancellationToken ct) =>
        (await _users.ApproveGroupRequestAsync(AdminId, id, ct)).ToActionResult(this);

    [HttpPost("group-requests/{id:int}/reject")]
    public async Task<ActionResult> RejectGroupRequest(int id, AdminNoteRequest request, CancellationToken ct) =>
        (await _users.RejectGroupRequestAsync(AdminId, id, request.Note, ct)).ToActionResult(this);

    // --- Şikayətlər ---------------------------------------------------------

    [HttpGet("reports")]
    public async Task<ActionResult<List<ReportDto>>> GetReports([FromQuery] ReportStatus? status, CancellationToken ct) =>
        Ok(await _reports.ListAsync(status, ct));

    [HttpPost("reports/{id:int}/resolve")]
    public async Task<ActionResult> ResolveReport(int id, ResolveReportRequest request, CancellationToken ct)
    {
        var result = await _reports.ResolveAsync(AdminId, id, request, ct);
        if (result.Succeeded && request.DeleteAnnouncement)
            await _cache.EvictByTagAsync(Hosting.OutputCachePolicies.Announcements, ct);
        return result.ToActionResult(this);
    }

    [HttpPost("reports/{id:int}/dismiss")]
    public async Task<ActionResult> DismissReport(int id, AdminNoteRequest request, CancellationToken ct) =>
        (await _reports.DismissAsync(AdminId, id, request.Note, ct)).ToActionResult(this);
}
