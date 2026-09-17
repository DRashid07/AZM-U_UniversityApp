using System.Net;
using System.Net.Http.Json;
using Azmiu.Shared.Dtos.Auth;

namespace Azmiu.Web.Services;

public sealed record ApiAuthResult(bool Succeeded, AuthResponse? Response, string? Error, HttpStatusCode? StatusCode)
{
    /// <summary>API tokeni rədd etdi (401) — sessiyanı silmək lazımdır; şəbəkə xətasında isə yox.</summary>
    public bool IsCredentialFailure => StatusCode == HttpStatusCode.Unauthorized;

    public static ApiAuthResult Ok(AuthResponse response) => new(true, response, null, HttpStatusCode.OK);
    public static ApiAuthResult Fail(string error, HttpStatusCode? status = null) => new(false, null, error, status);
}

public class AuthApiClient
{
    private const string ServerUnavailable = "Serverə qoşulmaq alınmadı. Bir az sonra yenidən cəhd edin.";

    private readonly HttpClient _http;

    public AuthApiClient(HttpClient http) => _http = http;

    /// <summary>Uğurlu qeydiyyat sessiya açmır — hesab e-poçt təsdiqindən sonra aktivləşir.</summary>
    public Task<(bool Succeeded, string? Error)> RegisterAsync(RegisterRequest request, CancellationToken ct = default) =>
        PostAsync("api/auth/register", request, ct);

    public Task<(bool Succeeded, string? Error)> ForgotPasswordAsync(string email, CancellationToken ct = default) =>
        PostAsync("api/auth/forgot-password", new ForgotPasswordRequest { Email = email }, ct);

    public Task<(bool Succeeded, string? Error)> ResetPasswordAsync(ResetPasswordRequest request, CancellationToken ct = default) =>
        PostAsync("api/auth/reset-password", request, ct);

    public Task<(bool Succeeded, string? Error)> ConfirmEmailAsync(Guid userId, string token, CancellationToken ct = default) =>
        PostAsync("api/auth/confirm-email", new ConfirmEmailRequest { UserId = userId, Token = token }, ct);

    public Task<ApiAuthResult> LoginAsync(LoginRequest request, CancellationToken ct = default) =>
        PostForAuthAsync("api/auth/login", request, ct);

    public Task<ApiAuthResult> LoginTwoFactorAsync(string twoFactorToken, string code, CancellationToken ct = default) =>
        PostForAuthAsync("api/auth/login-2fa", new LoginTwoFactorRequest { TwoFactorToken = twoFactorToken, Code = code }, ct);

    public Task<ApiAuthResult> RefreshAsync(string refreshToken, CancellationToken ct = default) =>
        PostForAuthAsync("api/auth/refresh", new RefreshRequest { RefreshToken = refreshToken }, ct);

    public async Task LogoutAsync(string refreshToken, CancellationToken ct = default)
    {
        try
        {
            using var _ = await _http.PostAsJsonAsync("api/auth/logout", new RefreshRequest { RefreshToken = refreshToken }, ct);
        }
        catch (HttpRequestException)
        {
            // Çıxış lokal olaraq yenə də tamamlanır — refresh token vaxtı bitəndə öz-özünə etibarsızlaşır.
        }
    }

    private async Task<(bool Succeeded, string? Error)> PostAsync<T>(string url, T body, CancellationToken ct)
    {
        try
        {
            using var response = await _http.PostAsJsonAsync(url, body, ct);
            return response.IsSuccessStatusCode
                ? (true, null)
                : (false, await ApiErrorReader.ExtractAsync(response, ct));
        }
        catch (HttpRequestException)
        {
            return (false, ServerUnavailable);
        }
    }

    private async Task<ApiAuthResult> PostForAuthAsync<T>(string url, T body, CancellationToken ct)
    {
        try
        {
            using var response = await _http.PostAsJsonAsync(url, body, ct);
            if (!response.IsSuccessStatusCode)
                return ApiAuthResult.Fail(await ApiErrorReader.ExtractAsync(response, ct), response.StatusCode);

            var auth = await response.Content.ReadFromJsonAsync<AuthResponse>(ct);
            return auth is null ? ApiAuthResult.Fail("Server cavabı oxunmadı.") : ApiAuthResult.Ok(auth);
        }
        catch (HttpRequestException)
        {
            return ApiAuthResult.Fail(ServerUnavailable);
        }
    }
}
