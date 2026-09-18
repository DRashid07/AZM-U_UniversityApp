using Azmiu.Shared.Dtos.Auth;
using Azmiu.Shared.Dtos.Profile;
using Azmiu.Web.Auth;

namespace Azmiu.Web.Services;

/// <summary>Profil səhifəsinin əməliyyatları. Şifrə dəyişəndə və hesab silinəndə BFF sessiyası da yenilənir.</summary>
public class ProfileApiClient : ApiClientBase
{
    private readonly BffTokenProvider _tokens;

    public ProfileApiClient(HttpClient http, BffTokenProvider tokens) : base(http, tokens) => _tokens = tokens;

    public Task<ProfileDto?> GetAsync(CancellationToken ct = default) =>
        GetOrDefaultAsync<ProfileDto>("api/profile", ct);

    public Task<ApiResult<ProfileDto>> UpdateAsync(UpdateProfileRequest request, CancellationToken ct = default) =>
        SendForResultAsync<ProfileDto>(HttpMethod.Put, "api/profile", request, ct);

    /// <summary>API başqa cihazlardakı sessiyaları bağlayır və bu sessiya üçün yeni tokenlər verir — onlar saxlanılır.</summary>
    public async Task<ApiResult<AuthResponse>> ChangePasswordAsync(ChangePasswordRequest request, CancellationToken ct = default)
    {
        var result = await SendForResultAsync<AuthResponse>(HttpMethod.Post, "api/profile/password", request, ct);
        if (result.Succeeded && result.Value is not null)
            await _tokens.ReplaceSessionTokensAsync(result.Value, ct);
        return result;
    }

    public Task<ApiResult<bool>> RequestEmailChangeAsync(ChangeEmailRequest request, CancellationToken ct = default) =>
        SendForResultAsync<bool>(HttpMethod.Post, "api/profile/email", request, ct);

    /// <summary>Linkdən gəlir — giriş olmadan da işləyir.</summary>
    public Task<ApiResult<bool>> ConfirmEmailChangeAsync(ConfirmEmailChangeRequest request, CancellationToken ct = default) =>
        SendForResultAsync<bool>(HttpMethod.Post, "api/auth/confirm-email-change", request, ct);

    public async Task<ApiResult<bool>> DeleteAccountAsync(DeleteAccountRequest request, CancellationToken ct = default)
    {
        var result = await SendForResultAsync<bool>(HttpMethod.Delete, "api/profile", request, ct);
        if (result.Succeeded)
            await _tokens.EndSessionAsync(ct);
        return result;
    }

    public Task<ApiResult<GroupChangeRequestDto>> RequestGroupChangeAsync(CreateGroupChangeRequest request, CancellationToken ct = default) =>
        SendForResultAsync<GroupChangeRequestDto>(HttpMethod.Post, "api/profile/group-request", request, ct);

    public Task<ApiResult<bool>> CancelGroupChangeAsync(CancellationToken ct = default) =>
        SendForResultAsync<bool>(HttpMethod.Delete, "api/profile/group-request", null, ct);
}
