using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.Caching.Memory;

namespace Azmiu.Web.Auth;

public static class BffClaims
{
    public const string SessionId = "sid";
    public const string GroupId = "group_id";
    public const string GroupCode = "group_code";
}

public class TokenSet
{
    public string AccessToken { get; set; } = string.Empty;
    public string RefreshToken { get; set; } = string.Empty;
    public DateTime AccessTokenExpiresAt { get; set; }
}

public interface ITokenStore
{
    Task SaveAsync(string sessionId, TokenSet tokens, CancellationToken ct = default);
    Task<TokenSet?> GetAsync(string sessionId, CancellationToken ct = default);
    Task RemoveAsync(string sessionId, CancellationToken ct = default);
}

/// <summary>
/// Tokenlər brauzerə getmir — cookie yalnız sessiya id-sini daşıyır.
/// Proses yenidən başlayanda sessiyalar itir; çox instansiyalı produksiya üçün paylaşılan store lazımdır.
/// </summary>
public class InMemoryTokenStore : ITokenStore
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromDays(8);
    private readonly IMemoryCache _cache;

    public InMemoryTokenStore(IMemoryCache cache) => _cache = cache;

    private static string Key(string sessionId) => $"tokens:{sessionId}";

    public Task SaveAsync(string sessionId, TokenSet tokens, CancellationToken ct = default)
    {
        _cache.Set(Key(sessionId), tokens, Lifetime);
        return Task.CompletedTask;
    }

    public Task<TokenSet?> GetAsync(string sessionId, CancellationToken ct = default) =>
        Task.FromResult(_cache.TryGetValue(Key(sessionId), out TokenSet? tokens) ? tokens : null);

    public Task RemoveAsync(string sessionId, CancellationToken ct = default)
    {
        _cache.Remove(Key(sessionId));
        return Task.CompletedTask;
    }
}

public class BffAuthenticationStateProvider : AuthenticationStateProvider
{
    private readonly IHttpContextAccessor _httpContextAccessor;
    private AuthenticationState? _cached;

    public BffAuthenticationStateProvider(IHttpContextAccessor httpContextAccessor) =>
        _httpContextAccessor = httpContextAccessor;

    public override Task<AuthenticationState> GetAuthenticationStateAsync()
    {
        if (_cached is not null)
            return Task.FromResult(_cached);

        var user = _httpContextAccessor.HttpContext?.User ?? new ClaimsPrincipal(new ClaimsIdentity());
        _cached = new AuthenticationState(user);
        return Task.FromResult(_cached);
    }
}
