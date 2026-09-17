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
}
