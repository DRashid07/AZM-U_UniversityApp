using System.Security.Claims;
using Azmiu.Api.Auth;
using Azmiu.Api.Entities;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;

namespace Azmiu.Api.OpenApi;

/// <summary>
/// Produksiyada sənədlər yalnız Admin rolu üçün açılır. Brauzerdən baxmaq üçün qısamüddətli
/// ayrıca cookie verilir (JWT brauzerdə saxlanılmır), API müştəriləri isə Bearer token ilə keçir.
/// </summary>
public static class DocsGateway
{
    public const string CookieScheme = "DocsCookie";

    public static IServiceCollection AddDocsGatewayAuthentication(this IServiceCollection services)
    {
        services.AddAuthentication()
            .AddCookie(CookieScheme, options =>
            {
                options.Cookie.Name = "azmiu_docs";
                options.Cookie.HttpOnly = true;
                options.Cookie.SameSite = SameSiteMode.Strict;
                options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
                options.ExpireTimeSpan = TimeSpan.FromMinutes(30);
                options.SlidingExpiration = false;
                options.LoginPath = "/docs-login";
                options.AccessDeniedPath = "/docs-login";
                options.Events = new CookieAuthenticationEvents
                {
                    OnRedirectToLogin = context =>
                    {
                        if (AcceptsHtml(context.Request))
                            context.Response.Redirect(context.RedirectUri);
                        else
                            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                        return Task.CompletedTask;
                    },
                    OnRedirectToAccessDenied = context =>
                    {
                        if (AcceptsHtml(context.Request))
                            context.Response.Redirect(context.RedirectUri);
                        else
                            context.Response.StatusCode = StatusCodes.Status403Forbidden;
                        return Task.CompletedTask;
                    }
                };
            });

        return services;
    }

    public static void MapDocsLogin(this WebApplication app)
    {
        var page = app.MapGet("/docs-login", async (HttpContext context, string? error, string? returnUrl) =>
        {
            var existing = await context.AuthenticateAsync(CookieScheme);
            if (existing.Succeeded && existing.Principal.IsInRole(Roles.Admin))
                return Results.Redirect(SafeReturnUrl(returnUrl));

            return Results.Content(LoginPageHtml(error is not null, returnUrl), "text/html; charset=utf-8");
        });
        page.ExcludeFromDescription();

        var submit = app.MapPost("/docs-login", async (HttpContext context, UserManager<ApplicationUser> users) =>
        {
            var form = await context.Request.ReadFormAsync();
            var email = form["email"].ToString().Trim();
            var password = form["password"].ToString();
            var returnUrl = form["returnUrl"].ToString();

            var failed = Results.Redirect($"/docs-login?error=1&returnUrl={Uri.EscapeDataString(returnUrl)}");

            if (email.Length == 0 || password.Length == 0)
                return failed;

            var user = await users.FindByEmailAsync(email);
            if (user is null || await users.IsLockedOutAsync(user) || !await users.CheckPasswordAsync(user, password))
                return failed;

            // 2FA aktiv olan hesab üçün sənəd qapısı parolla açılmır — kod tələb olunan axın burada yoxdur.
            if (await users.GetTwoFactorEnabledAsync(user))
                return failed;

            var roles = await users.GetRolesAsync(user);
            if (!roles.Contains(Roles.Admin))
                return failed;

            var identity = new ClaimsIdentity(CookieScheme);
            identity.AddClaim(new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()));
            identity.AddClaim(new Claim(ClaimTypes.Name, user.FullName ?? user.Email ?? string.Empty));
            identity.AddClaims(roles.Select(r => new Claim(ClaimTypes.Role, r)));

            await context.SignInAsync(CookieScheme, new ClaimsPrincipal(identity));
            return Results.Redirect(SafeReturnUrl(returnUrl));
        });
        submit.ExcludeFromDescription();
        submit.RequireRateLimiting("auth");
    }

    private static bool AcceptsHtml(HttpRequest request) =>
        request.Headers.Accept.ToString().Contains("text/html", StringComparison.OrdinalIgnoreCase);

    private static string SafeReturnUrl(string? returnUrl) =>
        !string.IsNullOrEmpty(returnUrl) && returnUrl.StartsWith('/') && !returnUrl.StartsWith("//")
            ? returnUrl
            : "/scalar";

    private static string LoginPageHtml(bool showError, string? returnUrl)
    {
        var errorHtml = showError
            ? """<p class="error">E-poçt və ya parol yanlışdır, yaxud hesabınızın admin rolu yoxdur.</p>"""
            : string.Empty;
        var returnValue = SafeReturnUrl(returnUrl);

        return $$"""
            <!doctype html>
            <html lang="az">
            <head>
            <meta charset="utf-8">
            <meta name="viewport" content="width=device-width, initial-scale=1">
            <meta name="robots" content="noindex, nofollow">
            <title>API sənədlərinə giriş</title>
            <style>
            :root { --bg:#F4F6FA; --surface:#ffffff; --text:#12213D; --muted:#5A6B87; --border:#DCE3EF; --accent:#1C4385; }
            @media (prefers-color-scheme: dark) {
              :root { --bg:#0E1726; --surface:#16233A; --text:#E6EDF8; --muted:#94A5C0; --border:#27374F; --accent:#F39313; }
            }
            * { box-sizing:border-box; }
            body { margin:0; min-height:100vh; display:flex; align-items:center; justify-content:center;
                   background:var(--bg); color:var(--text); font:15px/1.5 system-ui, sans-serif; }
            .card { width:min(380px, calc(100vw - 32px)); background:var(--surface); border:1px solid var(--border);
                    border-radius:12px; padding:28px; }
            h1 { margin:0 0 4px; font-size:1.2rem; }
            p.hint { margin:0 0 20px; color:var(--muted); font-size:.9rem; }
            label { display:block; margin:12px 0 4px; font-size:.85rem; color:var(--muted); }
            input { width:100%; padding:10px 12px; border:1px solid var(--border); border-radius:8px;
                    background:var(--bg); color:var(--text); font-size:.95rem; }
            input:focus { outline:2px solid var(--accent); outline-offset:1px; border-color:transparent; }
            button { width:100%; margin-top:20px; padding:11px; border:0; border-radius:8px;
                     background:var(--accent); color:#fff; font-size:.95rem; font-weight:600; cursor:pointer; }
            .error { margin:0 0 8px; padding:10px 12px; border-radius:8px; font-size:.85rem;
                     background:rgba(220,38,38,.1); color:#dc2626; border:1px solid rgba(220,38,38,.3); }
            </style>
            </head>
            <body>
            <main class="card">
            <h1>API sənədlərinə giriş</h1>
            <p class="hint">Bu səhifə yalnız Admin rollu istifadəçilər üçündür.</p>
            {{errorHtml}}
            <form method="post" action="/docs-login">
              <input type="hidden" name="returnUrl" value="{{returnValue}}">
              <label for="email">E-poçt</label>
              <input id="email" name="email" type="email" autocomplete="username" required>
              <label for="password">Parol</label>
              <input id="password" name="password" type="password" autocomplete="current-password" required>
              <button type="submit">Daxil ol</button>
            </form>
            </main>
            </body>
            </html>
            """;
    }
}
