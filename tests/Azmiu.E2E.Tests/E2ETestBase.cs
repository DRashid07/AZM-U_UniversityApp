using Microsoft.Playwright;
using OtpNet;

namespace Azmiu.E2E.Tests;

public abstract class E2ETestBase
{
    protected AppFixture Fixture { get; }

    protected E2ETestBase(AppFixture fixture) => Fixture = fixture;

    /// <summary>Səhifədəki JS xətaları və CSP pozuntuları (konsola "error" kimi düşür) toplanır.</summary>
    protected static List<string> CollectErrors(IPage page)
    {
        var errors = new List<string>();
        page.Console += (_, message) =>
        {
            // Font Awesome CDN testdə qəsdən bloklanır.
            if (message.Type == "error" && !message.Text.Contains("net::ERR_FAILED", StringComparison.Ordinal))
                errors.Add(message.Text);
        };
        page.PageError += (_, error) => errors.Add(error);
        return errors;
    }

    /// <summary>Formu göndərir və yönləndirmədən sonrakı yolu qaytarır (/login?error=... da ola bilər).</summary>
    protected static async Task<Uri> SubmitLoginAsync(IPage page, string email, string password, string? returnUrl = null)
    {
        await page.GotoAsync(returnUrl is null ? "/login" : "/login?returnUrl=" + Uri.EscapeDataString(returnUrl));
        await page.Locator("input[name='email']").FillAsync(email);
        await page.Locator("input[name='password']").FillAsync(password);
        await page.Locator("form[action='/account/login'] button[type='submit']").ClickAsync();
        await page.WaitForURLAsync(url =>
        {
            var uri = new Uri(url);
            return uri.AbsolutePath != "/login" || uri.Query.Contains("error=", StringComparison.Ordinal);
        });
        return new Uri(page.Url);
    }

    protected static async Task LoginAsync(IPage page, string email, string password, string? returnUrl = null)
    {
        var landed = await SubmitLoginAsync(page, email, password, returnUrl);
        Assert.True(landed.AbsolutePath != "/login", $"Giriş alınmadı: {Uri.UnescapeDataString(landed.Query)}");
    }

    protected static async Task LogoutAsync(IPage page)
    {
        await page.Locator(".az-user-btn").ClickAsync();
        await page.Locator("form[action='/account/logout'] button").First.ClickAsync();
        await page.WaitForURLAsync(url => new Uri(url).AbsolutePath == "/");
    }

    /// <summary>Addımın ortasına görə TOTP — server vaxtı ilə sərhəd fərqi testi pozmasın.</summary>
    protected static string Totp(string sharedKey, long step, int offset = 0) =>
        new Totp(Base32Encoding.ToBytes(sharedKey.Replace(" ", string.Empty).ToUpperInvariant()))
            .ComputeTotp(DateTimeOffset.FromUnixTimeSeconds((step + offset) * 30 + 15).UtcDateTime);

    /// <summary>Addımın son 10 saniyəsindədirsə növbəti addım gözlənilir; addım nömrəsi qaytarılır.</summary>
    protected static async Task<long> FreshTotpStepAsync()
    {
        var intoStep = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() % 30_000;
        if (intoStep > 20_000)
            await Task.Delay(TimeSpan.FromMilliseconds(30_000 - intoStep + 500));
        return DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 30;
    }
}
