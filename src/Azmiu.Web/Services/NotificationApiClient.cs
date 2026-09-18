using System.Security.Claims;
using Azmiu.Shared.Dtos.Notifications;
using Azmiu.Web.Auth;

namespace Azmiu.Web.Services;

public class NotificationApiClient : ApiClientBase
{
    public NotificationApiClient(HttpClient http, BffTokenProvider tokens) : base(http, tokens)
    {
    }

    public Task<NotificationListDto?> ListAsync(int limit = 20, int offset = 0, CancellationToken ct = default) =>
        GetOrDefaultAsync<NotificationListDto>($"api/notifications?limit={limit}&offset={offset}", ct);

    /// <summary>Başlıqdakı zəng: daxil olmayanlar üçün API-yə sorğu getmir, xəta olsa sıfır göstərilir.</summary>
    public async Task<int> UnreadCountAsync(ClaimsPrincipal user, CancellationToken ct = default) =>
        user.Identity?.IsAuthenticated == true
            ? await GetOrDefaultAsync<int>("api/notifications/unread-count", ct)
            : 0;

    public Task<ApiResult<int>> MarkReadAsync(int id, CancellationToken ct = default) =>
        SendForResultAsync<int>(HttpMethod.Post, $"api/notifications/{id}/read", null, ct);

    public Task<ApiResult<bool>> MarkAllReadAsync(CancellationToken ct = default) =>
        SendForResultAsync<bool>(HttpMethod.Post, "api/notifications/read-all", null, ct);
}
