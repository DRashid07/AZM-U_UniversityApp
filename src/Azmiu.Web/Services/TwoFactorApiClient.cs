using Azmiu.Shared.Dtos.Auth;
using Azmiu.Web.Auth;

namespace Azmiu.Web.Services;

/// <summary>Hesab təhlükəsizliyi səhifəsi üçün 2FA əməliyyatları (cari sessiyanın tokeni ilə).</summary>
public class TwoFactorApiClient : ApiClientBase
{
    public TwoFactorApiClient(HttpClient http, BffTokenProvider tokens) : base(http, tokens)
    {
    }

    public Task<ApiResult<TwoFactorStatusResponse>> GetStatusAsync(CancellationToken ct = default) =>
        SendForResultAsync<TwoFactorStatusResponse>(HttpMethod.Get, "api/auth/2fa/status", null, ct);

    public Task<ApiResult<TwoFactorSetupResponse>> GetSetupAsync(CancellationToken ct = default) =>
        SendForResultAsync<TwoFactorSetupResponse>(HttpMethod.Get, "api/auth/2fa/setup", null, ct);

    public Task<ApiResult<RecoveryCodesResponse>> EnableAsync(string code, CancellationToken ct = default) =>
        SendForResultAsync<RecoveryCodesResponse>(HttpMethod.Post, "api/auth/2fa/enable", new TwoFactorCodeRequest { Code = code }, ct);

    public Task<ApiResult<RecoveryCodesResponse>> RegenerateRecoveryCodesAsync(string code, CancellationToken ct = default) =>
        SendForResultAsync<RecoveryCodesResponse>(HttpMethod.Post, "api/auth/2fa/recovery-codes", new TwoFactorCodeRequest { Code = code }, ct);

    public Task<ApiResult<object>> DisableAsync(string code, CancellationToken ct = default) =>
        SendForResultAsync<object>(HttpMethod.Post, "api/auth/2fa/disable", new TwoFactorCodeRequest { Code = code }, ct);
}
