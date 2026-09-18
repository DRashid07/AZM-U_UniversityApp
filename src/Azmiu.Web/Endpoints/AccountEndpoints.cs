using System.Security.Claims;
using Azmiu.Shared.Dtos.Auth;
using Azmiu.Web.Auth;
using Azmiu.Web.Security;
using Azmiu.Web.Services;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;

namespace Azmiu.Web.Endpoints;

/// <summary>
/// Giriş/qeydiyyat/çıxış adi HTML form POST-larıdır: cookie yalnız HTTP sorğusu kontekstində yazıla bilər.
/// </summary>
public static class AccountEndpoints
{
    private const int MinFormFillSeconds = 3;

    /// <summary>Şifrə yoxlanandan sonra, kod daxil edilənə qədər ara token (5 dəq) — şifrələnmiş, yalnız /account yolunda.</summary>
    public const string TwoFactorCookie = "Azmiu.2fa";
    private const string TwoFactorCookiePurpose = "Azmiu.Web.TwoFactorCookie.v1";
    private const string TwoFactorExpired = "Doğrulama vaxtı bitib. Yenidən e-poçt və şifrə ilə daxil olun.";

    public const string NoticeConfirmEmail = "confirm-email";
    public const string NoticeCodeSent = "code-sent";
    public const string NoticePasswordReset = "password-reset";

    /// <summary>
    /// Səhifələr ünvandan yalnız açar qəbul edir — kənar link səhifəyə öz "uğur" mətnini yerləşdirə bilməsin.
    /// </summary>
    public static string? NoticeText(string? key) => key switch
    {
        NoticeConfirmEmail => "Təsdiq linki e-poçt ünvanınıza göndərildi. Daxil olmaq üçün əvvəlcə linkə klikləyin.",
        NoticeCodeSent => "Əgər bu e-poçt qeydiyyatdadırsa, 6 rəqəmli sıfırlama kodu göndərildi. Kod 15 dəqiqə etibarlıdır.",
        NoticePasswordReset => "Şifrə yeniləndi və bütün cihazlardakı sessiyalar bağlandı. İndi yeni şifrə ilə daxil olun.",
        _ => null
    };

    public static void MapAccountEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/account").DisableAntiforgery();

        group.MapPost("/login", async (HttpContext ctx, AuthApiClient authApi, ITokenStore store, IAntiforgery antiforgery, IDataProtectionProvider dataProtection) =>
        {
            if (!await IsValidAntiforgeryAsync(ctx, antiforgery))
                return Results.Redirect("/login?error=" + Enc("Sessiya etibarsızdır. Yenidən cəhd edin."));

            var form = await ctx.Request.ReadFormAsync();
            var email = form["email"].ToString().Trim();
            var returnUrl = form["returnUrl"].ToString();

            var result = await authApi.LoginAsync(new LoginRequest { Email = email, Password = form["password"].ToString() });
            if (!result.Succeeded || result.Response is null)
                return Results.Redirect($"/login?error={Enc(result.Error ?? "Giriş alınmadı.")}&email={Enc(email)}&returnUrl={Enc(returnUrl)}");

            if (result.Response.RequiresTwoFactor)
            {
                ctx.Response.Cookies.Append(
                    TwoFactorCookie,
                    dataProtection.CreateProtector(TwoFactorCookiePurpose).Protect(result.Response.TwoFactorToken),
                    new CookieOptions
                    {
                        HttpOnly = true,
                        SameSite = SameSiteMode.Strict,
                        Secure = ctx.Request.IsHttps,
                        Path = "/account",
                        MaxAge = TimeSpan.FromMinutes(5)
                    });
                return Results.LocalRedirect($"/login-2fa?returnUrl={Enc(SafeReturnUrl(returnUrl))}");
            }

            await SignInAsync(ctx, result.Response, store);
            return LocalRedirect(returnUrl);
        }).RequireRateLimiting("sign-in");

        group.MapPost("/login-2fa", async (HttpContext ctx, AuthApiClient authApi, ITokenStore store, IAntiforgery antiforgery, IDataProtectionProvider dataProtection) =>
        {
            if (!await IsValidAntiforgeryAsync(ctx, antiforgery))
                return Results.Redirect("/login?error=" + Enc("Sessiya etibarsızdır. Yenidən cəhd edin."));

            var form = await ctx.Request.ReadFormAsync();
            var returnUrl = SafeReturnUrl(form["returnUrl"].ToString());

            var twoFactorToken = ReadTwoFactorCookie(ctx, dataProtection);
            if (twoFactorToken is null)
                return Results.Redirect($"/login?error={Enc(TwoFactorExpired)}&returnUrl={Enc(returnUrl)}");

            var result = await authApi.LoginTwoFactorAsync(twoFactorToken, form["code"].ToString());
            if (!result.Succeeded || result.Response is null)
                return Results.Redirect($"/login-2fa?error={Enc(result.Error ?? "Kod qəbul olunmadı.")}&returnUrl={Enc(returnUrl)}");

            ctx.Response.Cookies.Delete(TwoFactorCookie, new CookieOptions { Path = "/account" });
            await SignInAsync(ctx, result.Response, store);
            return LocalRedirect(returnUrl);
        }).RequireRateLimiting("sign-in");

        group.MapPost("/register", async (HttpContext ctx, AuthApiClient authApi, IAntiforgery antiforgery, FormTimestamp formTimestamp) =>
        {
            if (!await IsValidAntiforgeryAsync(ctx, antiforgery))
                return Results.Redirect("/register?error=" + Enc("Sessiya etibarsızdır. Yenidən cəhd edin."));

            var form = await ctx.Request.ReadFormAsync();
            var request = new RegisterRequest
            {
                FullName = form["fullName"].ToString().Trim(),
                Email = form["email"].ToString().Trim(),
                Phone = form["phone"].ToString().Trim(),
                GroupId = int.TryParse(form["groupId"], out var groupId) ? groupId : 0,
                Password = form["password"].ToString(),
                ConfirmPassword = form["confirmPassword"].ToString(),
                Website = form["website"].ToString()
            };

            // Şifrə heç vaxt ünvana yazılmır — xəta olanda yalnız açıq sahələr geri qaytarılır.
            var back = $"&fullName={Enc(request.FullName)}&email={Enc(request.Email)}&phone={Enc(request.Phone)}&groupId={request.GroupId}";

            if (formTimestamp.Elapsed(form["form_loaded_at"].ToString()) is not { } elapsed)
                return Results.Redirect($"/register?error={Enc("Forma sessiyası tapılmadı. Səhifəni yeniləyib təkrar cəhd edin.")}{back}");

            if (elapsed < TimeSpan.FromSeconds(MinFormFillSeconds))
                return Results.Redirect($"/register?error={Enc("Form çox sürətli göndərildi. Bir az gözləyib təkrar cəhd edin.")}{back}");

            request.FormLoadedAt = DateTimeOffset.UtcNow.Subtract(elapsed).ToUnixTimeMilliseconds();

            if (form["terms"].ToString() != "on")
                return Results.Redirect($"/register?error={Enc("İstifadə qaydalarını qəbul etməlisiniz.")}{back}");

            var validationError = Validate(request);
            if (validationError is not null)
                return Results.Redirect($"/register?error={Enc(validationError)}{back}");

            var (succeeded, error) = await authApi.RegisterAsync(request);
            if (!succeeded)
                return Results.Redirect($"/register?error={Enc(error ?? "Qeydiyyat alınmadı.")}{back}");

            return Results.LocalRedirect($"/login?email={Enc(request.Email)}&notice={NoticeConfirmEmail}");
        }).RequireRateLimiting("sign-up");

        group.MapPost("/forgot-password", async (HttpContext ctx, AuthApiClient authApi, IAntiforgery antiforgery) =>
        {
            if (!await IsValidAntiforgeryAsync(ctx, antiforgery))
                return Results.Redirect("/forgot-password?error=" + Enc("Sessiya etibarsızdır. Yenidən cəhd edin."));

            var form = await ctx.Request.ReadFormAsync();
            var request = new ForgotPasswordRequest { Email = form["email"].ToString().Trim() };

            var validationError = Validate(request);
            if (validationError is not null)
                return Results.Redirect($"/forgot-password?error={Enc(validationError)}&email={Enc(request.Email)}");

            // API e-poçtun varlığını bildirmir; burada yalnız şəbəkə xətası ola bilər.
            var (succeeded, error) = await authApi.ForgotPasswordAsync(request.Email);
            if (!succeeded)
                return Results.Redirect($"/forgot-password?error={Enc(error ?? "Kod göndərilmədi.")}&email={Enc(request.Email)}");

            return Results.LocalRedirect($"/reset-password?email={Enc(request.Email)}&notice={NoticeCodeSent}");
        }).RequireRateLimiting("password-reset");

        group.MapPost("/reset-password", async (HttpContext ctx, AuthApiClient authApi, ITokenStore store, IAntiforgery antiforgery) =>
        {
            if (!await IsValidAntiforgeryAsync(ctx, antiforgery))
                return Results.Redirect("/reset-password?error=" + Enc("Sessiya etibarsızdır. Yenidən cəhd edin."));

            var form = await ctx.Request.ReadFormAsync();
            var request = new ResetPasswordRequest
            {
                Email = form["email"].ToString().Trim(),
                Code = form["code"].ToString().Trim(),
                NewPassword = form["password"].ToString(),
                ConfirmPassword = form["confirmPassword"].ToString()
            };

            var back = $"/reset-password?email={Enc(request.Email)}";

            var validationError = Validate(request);
            if (validationError is not null)
                return Results.Redirect($"{back}&error={Enc(validationError)}");

            var (succeeded, error) = await authApi.ResetPasswordAsync(request);
            if (!succeeded)
                return Results.Redirect($"{back}&error={Enc(error ?? "Şifrə yenilənmədi.")}");

            // Bu brauzerdə açıq sessiya varsa, o da bağlanır — API bütün refresh tokenləri artıq ləğv edib.
            await SignOutLocalAsync(ctx, store);
            return Results.LocalRedirect($"/login?email={Enc(request.Email)}&notice={NoticePasswordReset}");
        }).RequireRateLimiting("password-reset");

        // Qrupu silinmiş tələbə yeni qrup seçir. Cookie-dəki qrup claim-ləri də yenilənir: sessiya (sid) eyni qalır.
        group.MapPost("/group", async (HttpContext ctx, AccountApiClient account, IAntiforgery antiforgery) =>
        {
            if (ctx.User.Identity?.IsAuthenticated != true)
                return Results.LocalRedirect("/login?returnUrl=%2Fchoose-group");

            if (!await IsValidAntiforgeryAsync(ctx, antiforgery))
                return Results.LocalRedirect("/choose-group?error=" + Enc("Sessiya etibarsızdır. Yenidən cəhd edin."));

            var form = await ctx.Request.ReadFormAsync();
            if (!int.TryParse(form["groupId"], out var groupId) || groupId < 1)
                return Results.LocalRedirect("/choose-group?error=" + Enc("Qrupunu seç."));

            var result = await account.ChooseGroupAsync(groupId);
            if (!result.Succeeded || result.Value is null)
                return Results.LocalRedirect("/choose-group?error=" + Enc(result.Error ?? "Qrup yadda saxlanmadı."));

            await RefreshGroupClaimsAsync(ctx, result.Value);
            return Results.LocalRedirect("/schedule?joined=1");
        });

        group.MapPost("/logout", async (HttpContext ctx, AuthApiClient authApi, ITokenStore store, IAntiforgery antiforgery) =>
        {
            if (!await IsValidAntiforgeryAsync(ctx, antiforgery))
                return Results.Redirect("/");

            var sid = ctx.User.FindFirstValue(BffClaims.SessionId);
            if (sid is not null)
            {
                var tokens = await store.GetAsync(sid);
                if (tokens is not null)
                    await authApi.LogoutAsync(tokens.RefreshToken);
                await store.RemoveAsync(sid);
            }

            await ctx.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return Results.LocalRedirect("/");
        });
    }

    private static string? Validate(object request)
    {
        var context = new System.ComponentModel.DataAnnotations.ValidationContext(request);
        var results = new List<System.ComponentModel.DataAnnotations.ValidationResult>();
        return System.ComponentModel.DataAnnotations.Validator.TryValidateObject(request, context, results, validateAllProperties: true)
            ? null
            : string.Join(" ", results.Select(r => r.ErrorMessage));
    }

    private static async Task SignInAsync(HttpContext ctx, AuthResponse auth, ITokenStore store)
    {
        var sessionId = Guid.NewGuid().ToString("N");
        await store.SaveAsync(sessionId, new TokenSet
        {
            AccessToken = auth.AccessToken,
            RefreshToken = auth.RefreshToken,
            AccessTokenExpiresAt = auth.AccessTokenExpiresAt
        });

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, auth.User.Id.ToString()),
            new(ClaimTypes.Email, auth.User.Email),
            new(ClaimTypes.Name, auth.User.FullName),
            new(BffClaims.SessionId, sessionId)
        };

        if (auth.User.GroupId is { } groupId)
            claims.Add(new Claim(BffClaims.GroupId, groupId.ToString()));
        if (!string.IsNullOrWhiteSpace(auth.User.GroupCode))
            claims.Add(new Claim(BffClaims.GroupCode, auth.User.GroupCode));

        claims.AddRange(auth.User.Roles.Select(role => new Claim(ClaimTypes.Role, role)));

        await ctx.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme)),
            new AuthenticationProperties { IsPersistent = true });
    }

    private static async Task RefreshGroupClaimsAsync(HttpContext ctx, UserDto user)
    {
        var auth = await ctx.AuthenticateAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        if (!auth.Succeeded || auth.Principal is null)
            return;

        var claims = auth.Principal.Claims
            .Where(c => c.Type is not (BffClaims.GroupId or BffClaims.GroupCode))
            .ToList();
        if (user.GroupId is { } groupId)
            claims.Add(new Claim(BffClaims.GroupId, groupId.ToString()));
        if (!string.IsNullOrWhiteSpace(user.GroupCode))
            claims.Add(new Claim(BffClaims.GroupCode, user.GroupCode));

        await ctx.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme)),
            auth.Properties);
    }

    private static string? ReadTwoFactorCookie(HttpContext ctx, IDataProtectionProvider dataProtection)
    {
        var protectedValue = ctx.Request.Cookies[TwoFactorCookie];
        if (string.IsNullOrEmpty(protectedValue))
            return null;

        try
        {
            return dataProtection.CreateProtector(TwoFactorCookiePurpose).Unprotect(protectedValue);
        }
        catch (System.Security.Cryptography.CryptographicException)
        {
            return null;
        }
    }

    private static async Task SignOutLocalAsync(HttpContext ctx, ITokenStore store)
    {
        var sid = ctx.User.FindFirstValue(BffClaims.SessionId);
        if (sid is null)
            return;

        await store.RemoveAsync(sid);
        await ctx.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    }

    private static async Task<bool> IsValidAntiforgeryAsync(HttpContext ctx, IAntiforgery antiforgery)
    {
        try
        {
            await antiforgery.ValidateRequestAsync(ctx);
            return true;
        }
        catch (AntiforgeryValidationException)
        {
            return false;
        }
    }

    private static IResult LocalRedirect(string? returnUrl) =>
        Results.LocalRedirect(SafeReturnUrl(returnUrl));

    /// <summary>
    /// Brauzer tab/sətir sonu simvollarını atır: "/\t/evil.com" → "//evil.com". Belə ünvanlar da rədd edilir.
    /// </summary>
    internal static string SafeReturnUrl(string? returnUrl)
    {
        if (string.IsNullOrWhiteSpace(returnUrl))
            return "/";

        var value = returnUrl.Trim();

        if (value[0] != '/')
            return "/";

        if (value.Length > 1 && (value[1] == '/' || value[1] == '\\'))
            return "/";

        if (value.Any(char.IsControl))
            return "/";

        return value;
    }

    private static string Enc(string value) => Uri.EscapeDataString(value);
}
