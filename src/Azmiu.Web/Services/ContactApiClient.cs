using Azmiu.Shared.Dtos;
using Azmiu.Shared.Dtos.Contact;
using Azmiu.Shared.Enums;
using Azmiu.Web.Auth;

namespace Azmiu.Web.Services;

public class ContactApiClient : ApiClientBase
{
    public ContactApiClient(HttpClient http, BffTokenProvider tokens) : base(http, tokens)
    {
    }

    /// <summary>Daxil olmuş istifadəçinin tokeni də gedir — admin müraciətin hansı hesabdan gəldiyini görür.</summary>
    public Task<ApiResult<int>> SendAsync(CreateContactMessageRequest request, CancellationToken ct = default) =>
        SendForResultAsync<int>(HttpMethod.Post, "api/contact", request, ct);

    public async Task<PagedResult<ContactMessageDto>> ListAsync(ContactStatus? status, int page, int pageSize = 20, CancellationToken ct = default)
    {
        var url = $"api/contact?page={page}&pageSize={pageSize}" + (status is { } s ? $"&status={s}" : string.Empty);
        return await GetOrDefaultAsync<PagedResult<ContactMessageDto>>(url, ct)
               ?? new PagedResult<ContactMessageDto> { Page = page, PageSize = pageSize };
    }

    public Task<ApiResult<bool>> MarkHandledAsync(int id, CancellationToken ct = default) =>
        SendForResultAsync<bool>(HttpMethod.Post, $"api/contact/{id}/handled", null, ct);

    public Task<ApiResult<bool>> DeleteAsync(int id, CancellationToken ct = default) =>
        SendForResultAsync<bool>(HttpMethod.Delete, $"api/contact/{id}", null, ct);
}
