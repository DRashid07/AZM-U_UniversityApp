using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Azmiu.E2E.Tests;

[Collection("e2e")]
public class SiteTests : E2ETestBase
{
    public SiteTests(AppFixture fixture) : base(fixture) { }

    [Fact]
    public async Task HomePage_ShowsAzmiuLogo_WithoutPauseButtonOrScriptErrors()
    {
        var page = await Fixture.NewPageAsync();
        var errors = CollectErrors(page);

        var response = await page.GotoAsync("/");
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);

        Assert.Contains("nonce-", response!.Headers["content-security-policy"]);
        await Expect(page.Locator("header .az-logo-mark svg")).ToBeVisibleAsync();
        await Expect(page.Locator(".az-hero-card .az-dot-btn").First).ToBeVisibleAsync();
        await Expect(page.Locator("[data-pause]")).ToHaveCountAsync(0);
        await Expect(page.Locator("dialog#components-reconnect-modal")).ToHaveCountAsync(1);

        // CSP inline tema skriptini bloklasaydı, data-theme atributu olmazdı.
        Assert.NotNull(await page.Locator("html").GetAttributeAsync("data-theme"));
        Assert.Empty(errors);
    }

    [Fact]
    public async Task ManualSlideChange_StopsAutoplay()
    {
        var page = await Fixture.NewPageAsync();
        await page.Clock.InstallAsync();
        await page.GotoAsync("/");
        var dots = page.Locator(".az-hero-card .az-dot-btn");
        Assert.True(await dots.CountAsync() >= 2, "Demo məlumatında elan slaydları olmalıdır.");

        // Əvvəlcə avtomatik keçid işləyir (7 san).
        await page.Clock.RunForAsync(8_000);
        await Expect(dots.Nth(1)).ToHaveAttributeAsync("aria-current", "true");

        await page.Locator(".az-hero-card [data-prev]").ClickAsync();
        await Expect(dots.Nth(0)).ToHaveAttributeAsync("aria-current", "true");

        // Hover və fokus pauzası nəticəni təhrif etməsin: siçan çıxarılır, fokus götürülür.
        await page.Mouse.MoveAsync(0, 0);
        await page.EvaluateAsync("() => document.activeElement && document.activeElement.blur()");
        await page.Clock.RunForAsync(30_000);
        await Expect(dots.Nth(0)).ToHaveAttributeAsync("aria-current", "true");
    }

    [Fact]
    public async Task Student_CanLogInAndOut_ButCannotSeeAdmin()
    {
        var page = await Fixture.NewPageAsync();
        await LoginAsync(page, AppFixture.StudentEmail, AppFixture.StudentPassword);

        await Expect(page.Locator(".az-user-name")).ToHaveTextAsync("Nərmin");

        var admin = await page.GotoAsync("/admin");
        Assert.Equal(404, admin!.Status);
        await Expect(page.Locator(".az-state-title")).ToHaveTextAsync("Səhifə tapılmadı");

        await page.GotoAsync("/");
        await LogoutAsync(page);
        await Expect(page.Locator("header a[href='/login']").First).ToBeVisibleAsync();
    }

    [Fact]
    public async Task Admin_CanOpenAdminPanel()
    {
        var page = await Fixture.NewPageAsync();
        await LoginAsync(page, AppFixture.AdminEmail, AppFixture.AdminPassword, "/admin");

        Assert.Equal("/admin", new Uri(page.Url).AbsolutePath);
        await Expect(page).ToHaveTitleAsync("Admin paneli | AZMİU");
    }

    [Fact]
    public async Task AnonymousAdminRequest_Returns404()
    {
        var page = await Fixture.NewPageAsync();
        var response = await page.GotoAsync("/admin");
        Assert.Equal(404, response!.Status);
    }

    [Fact]
    public async Task WrongPassword_StaysOnLoginWithError()
    {
        var page = await Fixture.NewPageAsync();
        var landed = await SubmitLoginAsync(page, AppFixture.StudentEmail, "Yanlis12345");

        Assert.Equal("/login", landed.AbsolutePath);
        await Expect(page.Locator(".az-alert[role='alert']")).ToContainTextAsync("yanlışdır");
    }
}
