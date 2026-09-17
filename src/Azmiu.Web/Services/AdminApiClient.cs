using Azmiu.Shared.Dtos;
using Azmiu.Shared.Dtos.Admin;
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

    public async Task<List<TeacherDto>> GetTeachersAsync(CancellationToken ct = default) =>
        await GetOrDefaultAsync<List<TeacherDto>>("api/admin/teachers", ct) ?? new List<TeacherDto>();

    public Task<ApiResult<TeacherDto>> CreateTeacherAsync(CreateTeacherRequest request, CancellationToken ct = default) =>
        SendForResultAsync<TeacherDto>(HttpMethod.Post, "api/admin/teachers", request, ct);

    public Task<ApiResult<bool>> ResendInviteAsync(Guid teacherId, CancellationToken ct = default) =>
        SendForResultAsync<bool>(HttpMethod.Post, $"api/admin/teachers/{teacherId}/invite", null, ct);

    public Task<ApiResult<bool>> DeleteTeacherAsync(Guid teacherId, CancellationToken ct = default) =>
        SendForResultAsync<bool>(HttpMethod.Delete, $"api/admin/teachers/{teacherId}", null, ct);
}
