using Azmiu.Shared.Dtos;
using Azmiu.Shared.Dtos.Admin;
using Azmiu.Shared.Dtos.Announcements;
using Azmiu.Shared.Dtos.Profile;
using Azmiu.Shared.Enums;
using Azmiu.Web.Auth;

namespace Azmiu.Web.Services;

public class AdminApiClient : ApiClientBase
{
    public AdminApiClient(HttpClient http, BffTokenProvider tokens) : base(http, tokens)
    {
    }

    public async Task<PagedResult<AuditLogDto>> GetAuditAsync(int page, int pageSize, string? action, CancellationToken ct = default)
    {
        var url = $"api/admin/audit?page={page}&pageSize={pageSize}";
        if (!string.IsNullOrWhiteSpace(action))
            url += $"&action={Uri.EscapeDataString(action)}";

        return await GetOrDefaultAsync<PagedResult<AuditLogDto>>(url, ct)
               ?? new PagedResult<AuditLogDto> { Page = page, PageSize = pageSize };
    }

    public async Task<AdminOverviewDto> GetOverviewAsync(CancellationToken ct = default) =>
        await GetOrDefaultAsync<AdminOverviewDto>("api/admin/overview", ct) ?? new AdminOverviewDto();

    // --- Müəllimlər ---------------------------------------------------------

    public async Task<List<TeacherDto>> GetTeachersAsync(CancellationToken ct = default) =>
        await GetOrDefaultAsync<List<TeacherDto>>("api/admin/teachers", ct) ?? new List<TeacherDto>();

    public Task<ApiResult<TeacherDto>> CreateTeacherAsync(CreateTeacherRequest request, CancellationToken ct = default) =>
        SendForResultAsync<TeacherDto>(HttpMethod.Post, "api/admin/teachers", request, ct);

    public Task<ApiResult<bool>> ResendInviteAsync(Guid teacherId, CancellationToken ct = default) =>
        SendForResultAsync<bool>(HttpMethod.Post, $"api/admin/teachers/{teacherId}/invite", null, ct);

    public Task<ApiResult<bool>> DeleteTeacherAsync(Guid teacherId, CancellationToken ct = default) =>
        SendForResultAsync<bool>(HttpMethod.Delete, $"api/admin/teachers/{teacherId}", null, ct);

    // --- İstifadəçilər ------------------------------------------------------

    public async Task<PagedResult<AdminUserDto>> GetUsersAsync(AdminUserQuery query, CancellationToken ct = default)
    {
        var parts = new List<string> { $"page={query.Page}", $"pageSize={query.PageSize}", $"filter={query.Filter}" };
        if (!string.IsNullOrWhiteSpace(query.Search)) parts.Add("search=" + Uri.EscapeDataString(query.Search.Trim()));
        if (!string.IsNullOrWhiteSpace(query.Role)) parts.Add("role=" + Uri.EscapeDataString(query.Role));
        if (query.GroupId is { } groupId) parts.Add($"groupId={groupId}");

        return await GetOrDefaultAsync<PagedResult<AdminUserDto>>("api/admin/users?" + string.Join("&", parts), ct)
               ?? new PagedResult<AdminUserDto> { Page = query.Page, PageSize = query.PageSize };
    }

    public Task<ApiResult<int>> ApproveUsersAsync(IEnumerable<Guid> ids, CancellationToken ct = default) =>
        SendForResultAsync<int>(HttpMethod.Post, "api/admin/users/approve", new ApproveUsersRequest { UserIds = ids.ToList() }, ct);

    public Task<ApiResult<bool>> RejectUserAsync(Guid id, string? note, CancellationToken ct = default) =>
        SendForResultAsync<bool>(HttpMethod.Post, $"api/admin/users/{id}/reject", new AdminNoteRequest { Note = note }, ct);

    public Task<ApiResult<bool>> BlockUserAsync(Guid id, string reason, CancellationToken ct = default) =>
        SendForResultAsync<bool>(HttpMethod.Post, $"api/admin/users/{id}/block", new BlockUserRequest { Reason = reason }, ct);

    public Task<ApiResult<bool>> UnblockUserAsync(Guid id, CancellationToken ct = default) =>
        SendForResultAsync<bool>(HttpMethod.Post, $"api/admin/users/{id}/unblock", null, ct);

    public Task<ApiResult<bool>> SetUserGroupAsync(Guid id, int? groupId, CancellationToken ct = default) =>
        SendForResultAsync<bool>(HttpMethod.Put, $"api/admin/users/{id}/group", new SetUserGroupRequest { GroupId = groupId }, ct);

    public Task<ApiResult<bool>> GrantAdminAsync(Guid id, CancellationToken ct = default) =>
        SendForResultAsync<bool>(HttpMethod.Post, $"api/admin/users/{id}/admin", null, ct);

    public Task<ApiResult<bool>> RevokeAdminAsync(Guid id, CancellationToken ct = default) =>
        SendForResultAsync<bool>(HttpMethod.Delete, $"api/admin/users/{id}/admin", null, ct);

    // --- Qrup sorğuları -----------------------------------------------------

    public async Task<List<GroupChangeRequestDto>> GetGroupRequestsAsync(RequestStatus? status, CancellationToken ct = default) =>
        await GetOrDefaultAsync<List<GroupChangeRequestDto>>("api/admin/group-requests" + (status is { } s ? $"?status={s}" : string.Empty), ct)
        ?? new List<GroupChangeRequestDto>();

    public Task<ApiResult<bool>> ApproveGroupRequestAsync(int id, CancellationToken ct = default) =>
        SendForResultAsync<bool>(HttpMethod.Post, $"api/admin/group-requests/{id}/approve", null, ct);

    public Task<ApiResult<bool>> RejectGroupRequestAsync(int id, string? note, CancellationToken ct = default) =>
        SendForResultAsync<bool>(HttpMethod.Post, $"api/admin/group-requests/{id}/reject", new AdminNoteRequest { Note = note }, ct);

    // --- Şikayətlər ---------------------------------------------------------

    public async Task<List<ReportDto>> GetReportsAsync(ReportStatus? status, CancellationToken ct = default) =>
        await GetOrDefaultAsync<List<ReportDto>>("api/admin/reports" + (status is { } s ? $"?status={s}" : string.Empty), ct)
        ?? new List<ReportDto>();

    public Task<ApiResult<bool>> ResolveReportAsync(int id, bool deleteAnnouncement, string? note, CancellationToken ct = default) =>
        SendForResultAsync<bool>(HttpMethod.Post, $"api/admin/reports/{id}/resolve", new ResolveReportRequest { DeleteAnnouncement = deleteAnnouncement, Note = note }, ct);

    public Task<ApiResult<bool>> DismissReportAsync(int id, string? note, CancellationToken ct = default) =>
        SendForResultAsync<bool>(HttpMethod.Post, $"api/admin/reports/{id}/dismiss", new AdminNoteRequest { Note = note }, ct);
}
