using System.IO.Compression;
using System.Threading.RateLimiting;
using Azmiu.Web.Auth;
using Azmiu.Web.Components;
using Azmiu.Web.Endpoints;
using Azmiu.Web.Hosting;
using Azmiu.Web.Security;
using Azmiu.Web.Seo;
using Azmiu.Web.Services;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.ResponseCompression;
using Npgsql;

var builder = WebApplication.CreateBuilder(args);

builder.Configuration.AddJsonFile("appsettings.local.json", optional: true, reloadOnChange: true);
builder.Configuration.AddEnvironmentVariables();
builder.Configuration.AddCommandLine(args);

// V7 kimi: circuit və SignalR limitləri konfiqurasiyadan gəlir.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents(options =>
    {
        options.DetailedErrors = builder.Environment.IsDevelopment();
        options.DisconnectedCircuitMaxRetained =
            builder.Configuration.GetValue<int?>("Circuit:DisconnectedMaxRetained") ?? 150;
        options.DisconnectedCircuitRetentionPeriod = TimeSpan.FromSeconds(
            builder.Configuration.GetValue<int?>("Circuit:DisconnectedRetentionSeconds") ?? 120);
        options.MaxBufferedUnacknowledgedRenderBatches =
            builder.Configuration.GetValue<int?>("Circuit:MaxBufferedRenderBatches") ?? 5;
        options.JSInteropDefaultCallTimeout = TimeSpan.FromSeconds(
            builder.Configuration.GetValue<int?>("Circuit:JSInteropTimeoutSeconds") ?? 60);
    })
    .AddHubOptions(options =>
    {
        options.MaximumReceiveMessageSize = 64 * 1024;
        options.MaximumParallelInvocationsPerClient = 1;
        options.KeepAliveInterval = TimeSpan.FromSeconds(15);
        options.ClientTimeoutInterval = TimeSpan.FromSeconds(60);
    });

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
builder.Services.AddForwardedHeadersSupport(builder.Configuration, builder.Environment);
builder.Services.AddAzmiuDataProtection(builder.Configuration, builder.Environment);
builder.Services.AddSingleton<FormTimestamp>();

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = (context, _) =>
    {
        var http = context.HttpContext;
        var path = http.Request.Path;
        var page = path.StartsWithSegments("/contact") ? "/contact"
            : path.StartsWithSegments("/account/register") ? "/register"
            : path.StartsWithSegments("/account/forgot-password") ? "/forgot-password"
            : path.StartsWithSegments("/account/reset-password") ? "/reset-password"
            : path.StartsWithSegments("/account/login-2fa") ? "/login-2fa"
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

    foreach (var (policy, limit, window) in new[] { ("sign-in", 20, 60), ("sign-up", 10, 300), ("password-reset", 10, 300), ("contact", 5, 600) })
    {
        options.AddPolicy(policy, httpContext =>
            RateLimitPartition.GetFixedWindowLimiter(
                Azmiu.Web.Security.ClientPartition.Key(httpContext),
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = builder.Configuration.GetValue<int?>($"RateLimiting:{policy}:PermitLimit") ?? limit,
                    Window = TimeSpan.FromSeconds(window),
                    QueueLimit = 0
                }));
    }
});

builder.Services.AddScoped<AuthenticationStateProvider, BffAuthenticationStateProvider>();

// V7 kimi: development-də yaddaş, produksiyada PostgreSQL (restart və yeni revision sessiyaları silmir).
var tokenStoreProvider = builder.Configuration["TokenStore:Provider"]
    ?? (builder.Environment.IsDevelopment() ? "Memory" : "Postgres");
if (string.Equals(tokenStoreProvider, "Postgres", StringComparison.OrdinalIgnoreCase))
{
    var tokenStoreConnection = builder.Configuration.GetConnectionString("DefaultConnection");
    if (string.IsNullOrWhiteSpace(tokenStoreConnection))
        throw new InvalidOperationException("TokenStore:Provider=Postgres üçün ConnectionStrings:DefaultConnection təyin olunmalıdır.");

    tokenStoreConnection = new NpgsqlConnectionStringBuilder(tokenStoreConnection)
    {
        MaxPoolSize = builder.Configuration.GetValue<int?>("Database:MaxPoolSize") ?? 15,
        MinPoolSize = builder.Configuration.GetValue<int?>("Database:MinPoolSize") ?? 1,
        Timeout = builder.Configuration.GetValue<int?>("Database:ConnectionTimeoutSeconds") ?? 20
    }.ConnectionString;

    builder.Services.AddSingleton(NpgsqlDataSource.Create(tokenStoreConnection));
    builder.Services.AddSingleton<ITokenStore, PostgresTokenStore>();
    builder.Services.AddHostedService<TokenStoreCleanupService>();
}
else
{
    if (!builder.Environment.IsDevelopment() &&
        !(builder.Configuration.GetValue<bool?>("TokenStore:AllowMemoryInProduction") ?? false))
        throw new InvalidOperationException(
            "TokenStore:Provider=Memory produksiyada restart zamanı bütün sessiyaları itirir. " +
            "Postgres istifadə edin və ya şüurlu istisna üçün TokenStore:AllowMemoryInProduction=true qoyun.");

    builder.Services.AddSingleton<ITokenStore, InMemoryTokenStore>();
}

builder.Services.AddScoped<BffTokenProvider>();
builder.Services.AddScoped<SeoUrlService>();
builder.Services.AddScoped<SiteHeaderData>();

var apiBaseUrl = builder.Configuration["ApiBaseUrl"]
    ?? throw new InvalidOperationException("Konfiqurasiyada 'ApiBaseUrl' təyin olunmayıb.");

// 30 s: API sıfırdan ~20 s-də qalxır — 15 s-lik limitdə soyuq açılışda giriş və token yeniləməsi yarıda kəsilirdi.
builder.Services.AddHttpClient<AuthApiClient>(client =>
{
    client.BaseAddress = new Uri(apiBaseUrl);
    client.Timeout = TimeSpan.FromSeconds(builder.Configuration.GetValue<int?>("ApiClients:AuthTimeoutSeconds") ?? 30);
});
builder.Services.AddHttpClient<AccountApiClient>(client => client.BaseAddress = new Uri(apiBaseUrl));
builder.Services.AddHttpClient<ProfileApiClient>(client => client.BaseAddress = new Uri(apiBaseUrl));
builder.Services.AddHttpClient<NotificationApiClient>(client => client.BaseAddress = new Uri(apiBaseUrl));
builder.Services.AddHttpClient<AcademicApiClient>(client => client.BaseAddress = new Uri(apiBaseUrl));
builder.Services.AddHttpClient<ScheduleApiClient>(client => client.BaseAddress = new Uri(apiBaseUrl));
builder.Services.AddHttpClient<AnnouncementApiClient>(client => client.BaseAddress = new Uri(apiBaseUrl));
builder.Services.AddHttpClient<TwoFactorApiClient>(client => client.BaseAddress = new Uri(apiBaseUrl));
builder.Services.AddHttpClient<AdminApiClient>(client => client.BaseAddress = new Uri(apiBaseUrl));
builder.Services.AddHttpClient<ContactApiClient>(client => client.BaseAddress = new Uri(apiBaseUrl));
builder.Services.AddHttpClient<SiteContentApiClient>(client => client.BaseAddress = new Uri(apiBaseUrl));
// Bulud faylları böyük ola bilər — yükləmə/endirmə üçün ayrıca, daha uzun timeout.
builder.Services.AddHttpClient<CloudApiClient>(client =>
{
    client.BaseAddress = new Uri(apiBaseUrl);
    client.Timeout = TimeSpan.FromMinutes(builder.Configuration.GetValue<int?>("ApiClients:CloudTimeoutMinutes") ?? 5);
});
builder.Services.AddHttpClient(ApiWarmup.ClientName, client =>
{
    client.BaseAddress = new Uri(apiBaseUrl);
    client.Timeout = TimeSpan.FromSeconds(60);
});
builder.Services.AddHostedService<ApiWarmup>();

// Səhifələrin HTML-i (30–50 KB) Brotli ilə bir neçə dəfə kiçilir — hər keçiddə yüklənir, zəif internetdə ən çox bu hiss olunur.
// Statik fayllar (MapStaticAssets) əvvəlcədən sıxılmış verilir; bu, dinamik cavablar üçündür. İstisnalar aşağıda (UseWhen).
builder.Services.AddResponseCompression(options =>
{
    options.EnableForHttps = true;
    options.Providers.Add<BrotliCompressionProvider>();
    options.Providers.Add<GzipCompressionProvider>();
});
builder.Services.Configure<BrotliCompressionProviderOptions>(options => options.Level = CompressionLevel.Fastest);
builder.Services.Configure<GzipCompressionProviderOptions>(options => options.Level = CompressionLevel.Fastest);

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

app.UseForwardedHeadersSupport(app.Configuration, app.Environment);

// Sıxılmır: Blazor əlaqəsi (SignalR), fayllar (onsuz da sıxılmış və ya böyük) və hesab/admin cavabları (BREACH — sıxılmış
// ölçüdən gizli dəyər təxmin edilməsin). Formalardakı antiforgery tokeni hər cavabda yenidir, ona görə səhifələrdə risk yoxdur.
app.UseWhen(
    ctx => !(ctx.Request.Path.StartsWithSegments("/_blazor")
        || ctx.Request.Path.StartsWithSegments("/cloud")
        || ctx.Request.Path.StartsWithSegments("/media")
        || ctx.Request.Path.StartsWithSegments("/account")
        || ctx.Request.Path.StartsWithSegments("/admin")),
    branch => branch.UseResponseCompression());

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

app.UseSecurityHeaders();

app.MapGet("/health/live", () => Results.Json(new { status = "Healthy" }));
var readyHandler = async (ITokenStore store, CancellationToken ct) =>
    store is PostgresTokenStore postgres && !await postgres.IsHealthyAsync(ct)
        ? Results.Json(new { status = "Unhealthy", reason = "token-store" }, statusCode: StatusCodes.Status503ServiceUnavailable)
        : Results.Json(new { status = "Healthy" });
app.MapGet("/health/ready", readyHandler);
app.MapGet("/health/startup", readyHandler);

app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);

// Health probları konteynerin daxilindən http ilə gəlir — onları https-ə yönləndirmək probu pozardı.
if (!app.Environment.IsDevelopment())
{
    app.UseWhen(
        ctx => !ctx.Request.Path.StartsWithSegments("/health"),
        branch => branch.UseHttpsRedirection());
}

app.UseAuthentication();

// V7 kimi: admin paneli başqalarına ümumiyyətlə görünmür (403/login əvəzinə 404).
app.Use(async (context, next) =>
{
    if (context.Request.Path.StartsWithSegments("/admin") &&
        !(context.User.Identity?.IsAuthenticated == true && context.User.IsInRole("Admin")))
    {
        context.Response.StatusCode = StatusCodes.Status404NotFound;
        return;
    }
    await next();
});

app.UseAuthorization();
app.UseAntiforgery();
app.UseRateLimiter();

app.MapAccountEndpoints();
app.MapCloudEndpoints();
app.MapAdminFileEndpoints();
app.MapPublicFileEndpoints();
app.MapContactEndpoints();
app.MapSeoEndpoints();
app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();

public partial class Program { }
