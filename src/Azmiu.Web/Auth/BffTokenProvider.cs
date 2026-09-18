using Azmiu.Shared.Dtos.Auth;
using Azmiu.Web.Services;
using Microsoft.AspNetCore.Components.Authorization;

namespace Azmiu.Web.Auth;

/// <summary>
/// Cari sessiyanın access tokenini qaytarır; vaxtı bitməyə yaxındırsa refresh edir.
/// Eyni sessiya üçün paralel refresh-lər zolaqlı kilidlə ardıcıllaşdırılır — refresh token rotasiyası
/// iki sorğunun eyni köhnə tokenlə gəlib sessiyanı ləğv etməsinə yol verməsin.
/// </summary>
public class BffTokenProvider
{
    private static readonly SemaphoreSlim[] Stripes = Enumerable.Range(0, 64).Select(_ => new SemaphoreSlim(1, 1)).ToArray();

    private readonly ITokenStore _store;
    private readonly AuthApiClient _authApi;
    private readonly AuthenticationStateProvider _authState;

    public BffTokenProvider(ITokenStore store, AuthApiClient authApi, AuthenticationStateProvider authState)
    {
        _store = store;
        _authApi = authApi;
        _authState = authState;
    }

    /// <summary>
    /// Cari sessiyanın tokenlərini dəyişir: şifrə dəyişəndə API bütün köhnə refresh tokenləri ləğv edib bu sessiya
    /// üçün yenilərini qaytarır — saxlanmasa, istifadəçi növbəti refresh-də çıxış etmiş olardı.
    /// </summary>
    public async Task ReplaceSessionTokensAsync(AuthResponse auth, CancellationToken ct = default)
    {
        if (await SessionIdAsync() is not { } sid)
            return;

        await _store.SaveAsync(sid, new TokenSet
        {
            AccessToken = auth.AccessToken,
            RefreshToken = auth.RefreshToken,
            AccessTokenExpiresAt = auth.AccessTokenExpiresAt
        }, ct);
    }

    /// <summary>Sessiyanı bitirir (hesab silinəndə): cookie növbəti sorğuda rədd olunur, çünki tokenləri yoxdur.</summary>
    public async Task EndSessionAsync(CancellationToken ct = default)
    {
        if (await SessionIdAsync() is { } sid)
            await _store.RemoveAsync(sid, ct);
    }

    private async Task<string?> SessionIdAsync()
    {
        var state = await _authState.GetAuthenticationStateAsync();
        return state.User.FindFirst(BffClaims.SessionId)?.Value;
    }

    public async Task<string?> GetAccessTokenAsync(CancellationToken ct = default)
    {
        var state = await _authState.GetAuthenticationStateAsync();
        var sid = state.User.FindFirst(BffClaims.SessionId)?.Value;
        if (string.IsNullOrEmpty(sid))
            return null;

        var tokens = await _store.GetAsync(sid, ct);
        if (tokens is null)
            return null;

        if (DateTime.UtcNow < tokens.AccessTokenExpiresAt.AddSeconds(-30))
            return tokens.AccessToken;

        var stripe = Stripes[(sid.GetHashCode() & int.MaxValue) % Stripes.Length];
        await stripe.WaitAsync(ct);
        try
        {
            var latest = await _store.GetAsync(sid, ct);
            if (latest is null)
                return null;

            if (DateTime.UtcNow < latest.AccessTokenExpiresAt.AddSeconds(-30))
                return latest.AccessToken;

            var result = await _authApi.RefreshAsync(latest.RefreshToken, ct);
            if (!result.Succeeded || result.Response is null)
            {
                if (result.IsCredentialFailure)
                    await _store.RemoveAsync(sid, ct);
                return null;
            }

            var updated = new TokenSet
            {
                AccessToken = result.Response.AccessToken,
                RefreshToken = result.Response.RefreshToken,
                AccessTokenExpiresAt = result.Response.AccessTokenExpiresAt
            };
            await _store.SaveAsync(sid, updated, ct);
            return updated.AccessToken;
        }
        finally
        {
            stripe.Release();
        }
    }
}
