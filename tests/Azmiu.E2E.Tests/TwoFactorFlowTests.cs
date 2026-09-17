using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Azmiu.E2E.Tests;

[Collection("e2e")]
public class TwoFactorFlowTests : E2ETestBase
{
    private const string Password = "Passw0rd1";

    public TwoFactorFlowTests(AppFixture fixture) : base(fixture) { }

    [Fact]
    public async Task EnableTwoFactor_LoginWithCode_ThenDisable()
    {
        var email = await Fixture.RegisterConfirmedStudentAsync(Password);
        var step = await FreshTotpStepAsync();
        var page = await Fixture.NewPageAsync();
        var errors = CollectErrors(page);

        // 1. Aktivləşdirmə
        await LoginAsync(page, email, Password, "/security");
        Assert.Equal("/security", new Uri(page.Url).AbsolutePath);
        await Expect(page.Locator(".az-card-h .az-pill")).ToContainTextAsync("Söndürülüb");

        await page.GetByRole(AriaRole.Button, new() { Name = "Aktivləşdir" }).ClickAsync();
        await Expect(page.Locator(".az-2fa-qr img")).ToBeVisibleAsync();
        Assert.StartsWith("data:image/png;base64,", await page.Locator(".az-2fa-qr img").GetAttributeAsync("src"));
        var sharedKey = await page.Locator(".az-2fa-key").InnerTextAsync();

        await page.Locator(".az-2fa-confirm input").FillAsync("000000");
        await page.GetByRole(AriaRole.Button, new() { Name = "Təsdiqlə və aktivləşdir" }).ClickAsync();
        await Expect(page.Locator(".az-alert[role='alert']")).ToContainTextAsync("Kod yanlışdır");

        await page.Locator(".az-2fa-confirm input").FillAsync(Totp(sharedKey, step, -1));
        await page.GetByRole(AriaRole.Button, new() { Name = "Təsdiqlə və aktivləşdir" }).ClickAsync();
        await Expect(page.Locator(".az-2fa-codes li")).ToHaveCountAsync(10);
        var recoveryCode = await page.Locator(".az-2fa-codes li").First.InnerTextAsync();
        StringAssert(await page.Locator("a[download]").GetAttributeAsync("href"), recoveryCode);

        await page.GetByRole(AriaRole.Button, new() { Name = "Saxladım" }).ClickAsync();
        await Expect(page.Locator(".az-card-h .az-pill")).ToContainTextAsync("Aktivdir");

        // 2. Şifrə kifayət etmir: ikinci addım soruşulur
        await LogoutAsync(page);
        var landed = await SubmitLoginAsync(page, email, Password, "/schedule");
        Assert.Equal("/login-2fa", landed.AbsolutePath);
        await Expect(page.Locator(".az-user-btn")).ToHaveCountAsync(0);

        await page.Locator("input[name='code']").FillAsync("111111");
        await page.Locator("form[action='/account/login-2fa'] button").ClickAsync();
        await Expect(page.Locator(".az-alert[role='alert']")).ToContainTextAsync("Kod yanlışdır");

        await page.Locator("input[name='code']").FillAsync(Totp(sharedKey, step, 0));
        await page.Locator("form[action='/account/login-2fa'] button").ClickAsync();
        await page.WaitForURLAsync(url => new Uri(url).AbsolutePath == "/schedule");
        await Expect(page.Locator(".az-user-btn")).ToBeVisibleAsync();

        // 3. Söndürmə ehtiyat kodla
        await page.GotoAsync("/security");
        await Expect(page.Locator(".az-card-h .az-pill")).ToContainTextAsync("Aktivdir");
        await page.Locator(".az-2fa-confirm input").FillAsync(recoveryCode.ToLowerInvariant());
        await page.GetByRole(AriaRole.Button, new() { Name = "2FA-nı söndür" }).ClickAsync();
        await Expect(page.Locator(".az-card-h .az-pill")).ToContainTextAsync("Söndürülüb");

        // 4. Artıq yalnız şifrə
        await LogoutAsync(page);
        await LoginAsync(page, email, Password);
        Assert.Equal("/", new Uri(page.Url).AbsolutePath);
        Assert.Empty(errors);
    }

    [Fact]
    public async Task RecoveryCode_LogsIn_WhenPhoneIsNotAvailable()
    {
        var email = await Fixture.RegisterConfirmedStudentAsync(Password);
        var step = await FreshTotpStepAsync();
        var page = await Fixture.NewPageAsync();

        await LoginAsync(page, email, Password, "/security");
        await page.GetByRole(AriaRole.Button, new() { Name = "Aktivləşdir" }).ClickAsync();
        var sharedKey = await page.Locator(".az-2fa-key").InnerTextAsync();
        await page.Locator(".az-2fa-confirm input").FillAsync(Totp(sharedKey, step, 1));
        await page.GetByRole(AriaRole.Button, new() { Name = "Təsdiqlə və aktivləşdir" }).ClickAsync();
        var recoveryCode = await page.Locator(".az-2fa-codes li").Nth(3).InnerTextAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Saxladım" }).ClickAsync();
        await LogoutAsync(page);

        await SubmitLoginAsync(page, email, Password);
        await page.Locator("input[name='code']").FillAsync(recoveryCode);
        await page.Locator("form[action='/account/login-2fa'] button").ClickAsync();
        await Expect(page.Locator(".az-user-btn")).ToBeVisibleAsync();

        // Eyni ehtiyat kod ikinci dəfə işləmir.
        await LogoutAsync(page);
        await SubmitLoginAsync(page, email, Password);
        await page.Locator("input[name='code']").FillAsync(recoveryCode);
        await page.Locator("form[action='/account/login-2fa'] button").ClickAsync();
        await Expect(page.Locator(".az-alert[role='alert']")).ToContainTextAsync("Kod yanlışdır");
    }

    private static void StringAssert(string? downloadHref, string code)
    {
        Assert.NotNull(downloadHref);
        Assert.StartsWith("data:text/plain", downloadHref);
        Assert.Contains(code, Uri.UnescapeDataString(downloadHref!));
    }
}
