using System.Text.RegularExpressions;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Azmiu.E2E.Tests;

/// <summary>
/// Başlıq menyusu (UniAz üslubu, design/menyu): masaüstündə «Elanlar» açılan menyusu saylarla,
/// telefonda pill-in altından açılan kart — qrup açılır, linkə keçəndə və Esc ilə bağlanır.
/// </summary>
[Collection("e2e")]
public class HeaderMenuTests : E2ETestBase
{
    public HeaderMenuTests(AppFixture fixture) : base(fixture) { }

    [Fact]
    public async Task Desktop_AnnouncementsMenu_ShowsCounts_AndOpensStudentFeed()
    {
        var page = await Fixture.NewPageAsync();
        var errors = CollectErrors(page);
        await LoginAsync(page, AppFixture.StudentEmail, AppFixture.StudentPassword, "/");

        var trigger = page.Locator(".az-nav-trigger[data-dropdown='#azNavAnn']");
        await trigger.ClickAsync();
        await Expect(trigger).ToHaveAttributeAsync("aria-expanded", "true");

        var menu = page.Locator("#azNavAnn");
        await Expect(menu).ToBeVisibleAsync();
        // Hamısı, universitet, tələbə və «Mənim elanlarım» — saylar /api/announcements/overview-dan
        await Expect(menu.Locator(".n")).ToHaveCountAsync(4);
        await Expect(menu.Locator("a[href='/announcements']")).ToContainTextAsync("Bütün elanlar");
        await Expect(menu.Locator(".az-nav-menu-cta")).ToHaveAttributeAsync("href", "/announcements/new");

        await menu.Locator("a[href='/announcements?tab=student']").ClickAsync();
        await page.WaitForURLAsync(url => new Uri(url).Query.Contains("tab=student", StringComparison.Ordinal));
        await Expect(trigger).ToHaveClassAsync(new Regex(@"\bis-current\b"));

        Assert.Empty(errors);
    }

    [Fact]
    public async Task Phone_MenuCard_OpensGroup_NavigatesAndCloses()
    {
        var page = await Fixture.NewPageAsync();
        var errors = CollectErrors(page);
        await page.SetViewportSizeAsync(390, 844);
        await page.GotoAsync("/");

        var html = page.Locator("html");
        var burger = page.Locator(".az-burger");
        var open = new Regex(@"\baz-mnav-open\b");

        await burger.ClickAsync();
        await Expect(html).ToHaveClassAsync(open);
        await Expect(burger).ToHaveAttributeAsync("aria-expanded", "true");
        // Fokus birinci sətrə keçir (bağlı qrupun içindəki gizli linkə yox)
        Assert.True(await page.EvaluateAsync<bool>("() => document.activeElement.classList.contains('az-mnav-row')"));
        await Expect(page.Locator(".az-mnav-actions a[href='/login']")).ToBeVisibleAsync();

        // Esc bağlayır və fokusu burgerə qaytarır
        await page.Keyboard.PressAsync("Escape");
        await Expect(html).Not.ToHaveClassAsync(open);
        Assert.True(await page.EvaluateAsync<bool>("() => document.activeElement.classList.contains('az-burger')"));

        await burger.ClickAsync();
        await page.Locator(".az-mnav-group > summary", new() { HasText = "Kömək" }).ClickAsync();
        var faq = page.Locator(".az-mnav-sub a[href='/faq']");
        await Expect(faq).ToBeVisibleAsync();

        await faq.ClickAsync();
        await page.WaitForURLAsync(url => new Uri(url).AbsolutePath == "/faq");
        await Expect(html).Not.ToHaveClassAsync(open);
        await Expect(page.Locator("main h1")).ToContainTextAsync("Tez-tez verilən suallar");

        Assert.Empty(errors);
    }
}
