extern alias webapp;

using System.Net;
using System.Security.Claims;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using webapp::Azmiu.Web.Auth;
using webapp::Azmiu.Web.Endpoints;
using webapp::Azmiu.Web.Hosting;
using webapp::Azmiu.Web.Services;

namespace Azmiu.Tests;

/// <summary>Web (BFF) development rejimində; API ünvanı qəsdən əlçatmazdır — səhifələr bunu sakit göstərməlidir.</summary>
public class WebFactory : WebApplicationFactory<webapp::Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("ApiBaseUrl", "http://127.0.0.1:9");
    }

    public HttpClient CreateBrowser() => CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
}

public partial class WebTests : IClassFixture<WebFactory>
{
    private readonly WebFactory _factory;

    public WebTests(WebFactory factory) => _factory = factory;

    [GeneratedRegex("<script nonce=\"([^\"]+)\"")]
    private static partial Regex ScriptNonce();

    [GeneratedRegex("name=\"__RequestVerificationToken\" value=\"([^\"]+)\"")]
    private static partial Regex AntiforgeryField();

    [Fact]
    public async Task Pages_HaveCspWithPerResponseNonce_MatchingInlineScripts()
    {
        var client = _factory.CreateBrowser();

        using var first = await client.GetAsync("/login");
        using var second = await client.GetAsync("/login");

        var csp = first.Headers.GetValues("Content-Security-Policy").Single();
        var html = await first.Content.ReadAsStringAsync();
        var nonce = WebUtility.HtmlDecode(ScriptNonce().Match(html).Groups[1].Value);

        Assert.False(string.IsNullOrEmpty(nonce));
        Assert.Contains($"script-src 'self' 'nonce-{nonce}'", csp);
        Assert.Contains("frame-ancestors 'none'", csp);
        Assert.DoesNotContain("unsafe-eval", csp);
        // İkonlar və şriftlər saytın özündəndir; blob: — InputFile-ın şəkli kiçiltməsi üçün.
        Assert.DoesNotContain("https:", csp);
        Assert.Contains("img-src 'self' data: blob:", csp);
        Assert.Contains($"<script type=\"importmap\" nonce=\"{nonce}\"", html);
        Assert.DoesNotContain(nonce, second.Headers.GetValues("Content-Security-Policy").Single());
    }

    [Fact]
    public async Task Inline_ScriptsWithoutNonce_AreAbsent()
    {
        var html = await _factory.CreateBrowser().GetStringAsync("/");

        Assert.DoesNotMatch("<script>(?!</script>)", html);
        Assert.DoesNotContain("data-pause", html);
        Assert.Contains("viewBox=\"-1.7 0 199.4 170\"", html);
    }

    [Theory]
    [InlineData("/admin")]
    [InlineData("/admin/anything")]
    public async Task AdminArea_IsHiddenFromAnonymousUsers(string path)
    {
        using var response = await _factory.CreateBrowser().GetAsync(path);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData("/health/live")]
    [InlineData("/health/ready")]
    [InlineData("/health/startup")]
    public async Task HealthEndpoints_AreHealthy_WithMemoryTokenStore(string path)
    {
        using var response = await _factory.CreateBrowser().GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task SecurityPage_RequiresLogin()
    {
        using var response = await _factory.CreateBrowser().GetAsync("/security");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.StartsWith("/login", response.Headers.Location!.OriginalString.Replace("http://localhost", string.Empty));
    }

    [Fact]
    public async Task TwoFactorStep_WithoutPendingCookie_ReturnsToLogin()
    {
        var client = _factory.CreateBrowser();
        var page = await client.GetStringAsync("/login-2fa?returnUrl=%2Fschedule");
        Assert.Contains("action=\"/account/login-2fa\"", page);

        using var post = await client.PostAsync("/account/login-2fa", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = AntiforgeryField().Match(page).Groups[1].Value,
            ["code"] = "123456",
            ["returnUrl"] = "/schedule"
        }));

        Assert.Equal(HttpStatusCode.Redirect, post.StatusCode);
        var location = Uri.UnescapeDataString(post.Headers.Location!.OriginalString);
        Assert.StartsWith("/login?error=", location);
        Assert.Contains("Doğrulama vaxtı bitib", location);
    }

    [Fact]
    public async Task TwoFactorStep_WithForgedCookie_IsRejected()
    {
        var client = _factory.CreateBrowser();
        var page = await client.GetStringAsync("/login-2fa");

        using var request = new HttpRequestMessage(HttpMethod.Post, "/account/login-2fa")
        {
            Content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = AntiforgeryField().Match(page).Groups[1].Value,
                ["code"] = "123456"
            })
        };
        // Açıq JWT (və ya başqa sayt üçün şifrələnmiş dəyər) cookie kimi qəbul olunmur.
        request.Headers.Add("Cookie", $"{AccountEndpoints.TwoFactorCookie}=eyJhbGciOiJIUzI1NiJ9.e30.abc");

        using var post = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Redirect, post.StatusCode);
        Assert.StartsWith("/login?error=", post.Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task Pages_AreCompressed_ButAdminResponsesAreNot()
    {
        var client = _factory.CreateBrowser();

        using var home = new HttpRequestMessage(HttpMethod.Get, "/");
        home.Headers.AcceptEncoding.ParseAdd("br, gzip");
        using var page = await client.SendAsync(home);
        Assert.Equal("br", Assert.Single(page.Content.Headers.ContentEncoding));

        // /admin qonağa 404 səhifəsi (HTML) qaytarır — sıxılmamalıdır (BREACH istisnası)
        using var admin = new HttpRequestMessage(HttpMethod.Get, "/admin");
        admin.Headers.AcceptEncoding.ParseAdd("br, gzip");
        using var hidden = await client.SendAsync(admin);
        Assert.Equal("text/html", hidden.Content.Headers.ContentType?.MediaType);
        Assert.Empty(hidden.Content.Headers.ContentEncoding);
    }

    [GeneratedRegex(@"((?:\.fa-[a-z0-9-]+:before,?)+)\{content:""\\[0-9a-f]+""\}")]
    private static partial Regex FaIconRule();

    [GeneratedRegex(@"\.fa-([a-z0-9-]+):before")]
    private static partial Regex FaIconName();

    [GeneratedRegex(@"ikonlar: ([^*]+)\*/")]
    private static partial Regex SubsetList();

    [GeneratedRegex(@"\bfa-([a-z0-9]+(?:-[a-z0-9]+)*)")]
    private static partial Regex FaClass();

    [GeneratedRegex(@"content:\s*""\\([ef][0-9a-f]{3})""")]
    private static partial Regex CssCodepoint();

    /// <summary>
    /// Saytın ikonları kiçik şriftlərdən gəlir (lib/fontawesome/css/subset.css). Koda yeni ikon əlavə olunub skript
    /// (scripts/fonts/subset-icons.mjs) işlədilməsə, ikon yenə görünür, amma brauzer onun üçün ~150 KB-lıq tam şrifti yükləyir.
    /// Axtarış skriptinki ilə eynidir: "fa-bell" kimi siniflər və CSS-dəki xam kod nöqtələri.
    /// </summary>
    [Fact]
    public void IconSubset_CoversEveryIconInSource()
    {
        var web = _factory.Services.GetRequiredService<IWebHostEnvironment>().ContentRootPath;
        var css = Path.Combine(web, "wwwroot", "lib", "fontawesome", "css");
        var icons = FaIconRule().Matches(File.ReadAllText(Path.Combine(css, "all.min.css")))
            .SelectMany(rule => FaIconName().Matches(rule.Groups[1].Value).Select(name => name.Groups[1].Value))
            .ToHashSet();
        var listed = SubsetList().Match(File.ReadAllText(Path.Combine(css, "subset.css"))).Groups[1].Value
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .ToHashSet();

        string[] skip = ["bin", "obj", "node_modules", "uploads", "fontawesome"];
        string[] extensions = [".razor", ".cs", ".cshtml", ".js", ".html", ".css"];
        var missing = new SortedSet<string>();
        foreach (var project in new[] { web, Path.Combine(web, "..", "Azmiu.Shared"), Path.Combine(web, "..", "Azmiu.Api") })
        {
            foreach (var file in Directory.EnumerateFiles(Path.GetFullPath(project), "*", SearchOption.AllDirectories))
            {
                if (!extensions.Contains(Path.GetExtension(file)) || Path.GetRelativePath(project, file).Split(Path.DirectorySeparatorChar).Any(skip.Contains))
                    continue;

                var text = File.ReadAllText(file);
                missing.UnionWith(FaClass().Matches(text).Select(m => m.Groups[1].Value).Where(name => icons.Contains(name) && !listed.Contains(name)));
                if (file.EndsWith(".css", StringComparison.Ordinal))
                    missing.UnionWith(CssCodepoint().Matches(text).Select(m => "\\" + m.Groups[1].Value).Where(code => !listed.Contains(code)));
            }
        }

        Assert.True(icons.Count > 1000 && listed.Count > 50, "all.min.css və ya subset.css oxunmadı");
        Assert.True(missing.Count == 0, "subset.css-də olmayan ikonlar — scripts/fonts/subset-icons.mjs-i işlədin: " + string.Join(", ", missing));
    }

    [Theory]
    [InlineData(null, "/")]
    [InlineData("", "/")]
    [InlineData("/schedule?tab=1", "/schedule?tab=1")]
    [InlineData("https://evil.example", "/")]
    [InlineData("//evil.example", "/")]
    [InlineData("/\\evil.example", "/")]
    [InlineData("/\t/evil.example", "/")]
    [InlineData("schedule", "/")]
    public void SafeReturnUrl_OnlyAllowsLocalPaths(string? input, string expected) =>
        Assert.Equal(expected, AccountEndpoints.SafeReturnUrl(input));
}

public class BffTokenProviderTests
{
    private const string SessionId = "session-1";

    private sealed class FakeTokenStore : ITokenStore
    {
        private readonly Dictionary<string, TokenSet> _sets = new();

        public FakeTokenStore(TokenSet? initial) { if (initial is not null) _sets[SessionId] = initial; }

        public Task SaveAsync(string sessionId, TokenSet tokens, CancellationToken ct = default) { lock (_sets) _sets[sessionId] = tokens; return Task.CompletedTask; }
        public Task<TokenSet?> GetAsync(string sessionId, CancellationToken ct = default) { lock (_sets) return Task.FromResult(_sets.GetValueOrDefault(sessionId)); }
        public Task RemoveAsync(string sessionId, CancellationToken ct = default) { lock (_sets) _sets.Remove(sessionId); return Task.CompletedTask; }
        public bool Contains(string sessionId) { lock (_sets) return _sets.ContainsKey(sessionId); }
    }

    private sealed class StubHandler(Func<HttpResponseMessage> respond, TimeSpan? delay = null) : HttpMessageHandler
    {
        public int Calls;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Interlocked.Increment(ref Calls);
            if (delay is { } d)
                await Task.Delay(d, ct);
            return respond();
        }
    }

    private sealed class SessionAuthState : AuthenticationStateProvider
    {
        public override Task<AuthenticationState> GetAuthenticationStateAsync() =>
            Task.FromResult(new AuthenticationState(new ClaimsPrincipal(new ClaimsIdentity(
                new[] { new Claim(BffClaims.SessionId, SessionId) }, "test"))));
    }

    private static TokenSet Tokens(string access, TimeSpan expiresIn) => new()
    {
        AccessToken = access,
        RefreshToken = "refresh-" + access,
        AccessTokenExpiresAt = DateTime.UtcNow.Add(expiresIn)
    };

    private static HttpResponseMessage Json(HttpStatusCode status, string body) =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    private static BffTokenProvider Provider(FakeTokenStore store, StubHandler handler) =>
        new(store, new AuthApiClient(new HttpClient(handler) { BaseAddress = new Uri("http://api.test/") }), new SessionAuthState());

    private static readonly string FreshResponse = System.Text.Json.JsonSerializer.Serialize(new
    {
        accessToken = "new-access",
        refreshToken = "new-refresh",
        accessTokenExpiresAt = DateTime.UtcNow.AddMinutes(15),
        user = new { email = "a@b.c" }
    });

    [Fact]
    public async Task FreshToken_IsReturnedWithoutCallingApi()
    {
        var handler = new StubHandler(() => throw new InvalidOperationException("çağırılmamalı idi"));
        var token = await Provider(new FakeTokenStore(Tokens("current", TimeSpan.FromMinutes(10))), handler).GetAccessTokenAsync();

        Assert.Equal("current", token);
        Assert.Equal(0, handler.Calls);
    }

    [Fact]
    public async Task ExpiringToken_IsRefreshedAndSaved()
    {
        var store = new FakeTokenStore(Tokens("old", TimeSpan.FromSeconds(5)));
        var handler = new StubHandler(() => Json(HttpStatusCode.OK, FreshResponse));

        var token = await Provider(store, handler).GetAccessTokenAsync();

        Assert.Equal("new-access", token);
        Assert.Equal("new-refresh", (await store.GetAsync(SessionId))!.RefreshToken);
    }

    [Fact]
    public async Task RejectedRefresh_RemovesSession()
    {
        var store = new FakeTokenStore(Tokens("old", TimeSpan.FromSeconds(-5)));
        var handler = new StubHandler(() => Json(HttpStatusCode.Unauthorized, """{"error":"Sessiya bitib."}"""));

        Assert.Null(await Provider(store, handler).GetAccessTokenAsync());
        Assert.False(store.Contains(SessionId));
    }

    [Fact]
    public async Task NetworkError_KeepsSession()
    {
        var store = new FakeTokenStore(Tokens("old", TimeSpan.FromSeconds(-5)));
        var handler = new StubHandler(() => throw new HttpRequestException("API əlçatmazdır"));

        Assert.Null(await Provider(store, handler).GetAccessTokenAsync());
        Assert.True(store.Contains(SessionId));
    }

    [Fact]
    public async Task ParallelRequests_RefreshOnlyOnce()
    {
        var store = new FakeTokenStore(Tokens("old", TimeSpan.FromSeconds(-5)));
        var handler = new StubHandler(() => Json(HttpStatusCode.OK, FreshResponse), TimeSpan.FromMilliseconds(150));

        var tokens = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Provider(store, handler).GetAccessTokenAsync()));

        Assert.All(tokens, t => Assert.Equal("new-access", t));
        Assert.Equal(1, handler.Calls);
    }
}

public class ApiWarmupTests
{
    private sealed class CountingHandler : HttpMessageHandler
    {
        public int Calls;
        public string? Path;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref Calls);
            Path = request.RequestUri?.AbsolutePath;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
        }
    }

    private sealed class Factory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false) { BaseAddress = new Uri("http://api.test/") };
    }

    /// <summary>Web qalxan kimi API bir dəfə oyadılır (soyuq açılışlar üst-üstə düşsün); konfiqurasiya ilə söndürülür.</summary>
    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public async Task Warmup_PingsApiHealthOnce_UnlessDisabled(bool enabled, int expectedCalls)
    {
        var handler = new CountingHandler();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ApiWarmup:Enabled"] = enabled.ToString() })
            .Build();
        using var warmup = new ApiWarmup(new Factory(handler), configuration, NullLogger<ApiWarmup>.Instance);

        await warmup.StartAsync(CancellationToken.None);
        await warmup.ExecuteTask!;

        Assert.Equal(expectedCalls, handler.Calls);
        if (enabled)
            Assert.Equal("/health/live", handler.Path);
    }
}
