using System.Threading.RateLimiting;
using Azmiu.Web.Auth;
using Azmiu.Web.Components;
using Azmiu.Web.Endpoints;
using Azmiu.Web.Security;
using Azmiu.Web.Services;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Components.Authorization;

var builder = WebApplication.CreateBuilder(args);

builder.Configuration.AddJsonFile("appsettings.local.json", optional: true, reloadOnChange: true);
builder.Configuration.AddEnvironmentVariables();
builder.Configuration.AddCommandLine(args);

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents(options => options.DetailedErrors = builder.Environment.IsDevelopment());

// Default encoder "ə", "ı", "Ü" kimi hərfləri &#x...; şəklində yazır — HTML şişir və mənbə oxunmur.
builder.Services.Configure<Microsoft.Extensions.WebEncoders.WebEncoderOptions>(options =>
    options.TextEncoderSettings = new System.Text.Encodings.Web.TextEncoderSettings(System.Text.Unicode.UnicodeRanges.All));

builder.Services.AddCascadingAuthenticationState();
builder.Services.AddAuthorization();
builder.Services.AddHttpContextAccessor();
builder.Services.AddMemoryCache();

var secureCookies = builder.Configuration.GetValue<bool?>("Cookies:SecureAlways") ?? !builder.Environment.IsDevelopment();
var cookieSecurePolicy = secureCookies ? CookieSecurePolicy.Always : CookieSecurePolicy.SameAsRequest;

builder.Services.AddAntiforgery(options => options.Cookie.SecurePolicy = cookieSecurePolicy);
builder.Services.AddSingleton<FormTimestamp>();

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = (context, _) =>
    {
        var http = context.HttpContext;
        var path = http.Request.Path;
        var page = path.StartsWithSegments("/account/register") ? "/register"
            : path.StartsWithSegments("/account/forgot-password") ? "/forgot-password"
            : path.StartsWithSegments("/account/reset-password") ? "/reset-password"
            : "/login";
        var retryAfter = context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var window)
            ? (int)window.TotalSeconds
            : 60;

        http.Response.StatusCode = StatusCodes.Status302Found;
        http.Response.Headers.RetryAfter = retryAfter.ToString();
        http.Response.Headers.Location =
            page + "?error=" + Uri.EscapeDataString("Çox sayda cəhd. Bir neçə dəqiqədən sonra yenidən yoxlayın.");
        return ValueTask.CompletedTask;
    };

    foreach (var (policy, limit, window) in new[] { ("sign-in", 20, 60), ("sign-up", 10, 300), ("password-reset", 10, 300) })
    {
        options.AddPolicy(policy, httpContext =>
            RateLimitPartition.GetFixedWindowLimiter(
                httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = builder.Configuration.GetValue<int?>($"RateLimiting:{policy}:PermitLimit") ?? limit,
                    Window = TimeSpan.FromSeconds(window),
                    QueueLimit = 0
                }));
    }
});

builder.Services.AddScoped<AuthenticationStateProvider, BffAuthenticationStateProvider>();
builder.Services.AddSingleton<ITokenStore, InMemoryTokenStore>();
builder.Services.AddScoped<BffTokenProvider>();

var apiBaseUrl = builder.Configuration["ApiBaseUrl"]
    ?? throw new InvalidOperationException("Konfiqurasiyada 'ApiBaseUrl' təyin olunmayıb.");

builder.Services.AddHttpClient<AuthApiClient>(client =>
{
    client.BaseAddress = new Uri(apiBaseUrl);
    client.Timeout = TimeSpan.FromSeconds(15);
});
builder.Services.AddHttpClient<AcademicApiClient>(client => client.BaseAddress = new Uri(apiBaseUrl));
builder.Services.AddHttpClient<ScheduleApiClient>(client => client.BaseAddress = new Uri(apiBaseUrl));
builder.Services.AddHttpClient<AnnouncementApiClient>(client => client.BaseAddress = new Uri(apiBaseUrl));

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.Cookie.Name = "Azmiu.Auth";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.Cookie.SecurePolicy = cookieSecurePolicy;
        options.LoginPath = "/login";
        options.AccessDeniedPath = "/forbidden";
        options.ExpireTimeSpan = TimeSpan.FromDays(7);
        options.SlidingExpiration = true;

        // Cookie yalnız sessiya id-sini daşıyır. Tokeni olmayan sessiya (Web restartı, refresh token ləğvi)
        // "daxil olmuş, amma heç nə işləmir" vəziyyəti yaratmasın deyə cookie rədd edilir.
        options.Events.OnValidatePrincipal = async context =>
        {
            var sid = context.Principal?.FindFirst(BffClaims.SessionId)?.Value;
            var store = context.HttpContext.RequestServices.GetRequiredService<ITokenStore>();
            if (sid is null || await store.GetAsync(sid, context.HttpContext.RequestAborted) is null)
            {
                context.RejectPrincipal();
                await Microsoft.AspNetCore.Authentication.AuthenticationHttpContextExtensions.SignOutAsync(
                    context.HttpContext, CookieAuthenticationDefaults.AuthenticationScheme);
            }
        };
    });

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.Use(async (context, next) =>
{
    var headers = context.Response.Headers;
    headers.XContentTypeOptions = "nosniff";
    headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
    headers.XFrameOptions = "DENY";
    await next();
});

app.MapGet("/health/live", () => Results.Json(new { status = "Healthy" }));

app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();
app.UseRateLimiter();

app.MapAccountEndpoints();
app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
