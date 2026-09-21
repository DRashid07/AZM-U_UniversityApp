using System.Text.RegularExpressions;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Azmiu.E2E.Tests;

/// <summary>
/// Başlıq menyusu: masaüstündə «Elanlar» açılan menyusu saylarla (UniAz üslubu, design/menyu),
/// telefonda isə alt naviqasiya zolağı və aşağıdan qalxan menyu lövhəsi (design/mobil).
/// </summary>
[Collection("e2e")]
public class HeaderMenuTests : E2ETestBase
{
    private static readonly Regex MenuOpen = new(@"\baz-mnav-open\b");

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
    public async Task Phone_TabBar_OpensSheet_NavigatesAndCloses()
    {
        var page = await Fixture.NewPageAsync();
        var errors = CollectErrors(page);
        await page.SetViewportSizeAsync(390, 844);
        await page.GotoAsync("/");

        var html = page.Locator("html");
        var menuTab = page.Locator(".az-tabbar-item[data-mnav-open]");

        // Telefonda naviqasiya alt zolaqdadır: burger gizlidir, zolaqda beş yer var (qonaqda «Giriş»)
        await Expect(page.Locator(".az-burger")).ToBeHiddenAsync();
        await Expect(page.Locator(".az-tabbar > *")).ToHaveCountAsync(5);
        await Expect(page.Locator(".az-tabbar-item[href='/']")).ToHaveClassAsync(new Regex(@"\bis-on\b"));
        await Expect(page.Locator(".az-tabbar-item[href='/login']")).ToBeVisibleAsync();

        await menuTab.ClickAsync();
        await Expect(html).ToHaveClassAsync(MenuOpen);
        await Expect(menuTab).ToHaveAttributeAsync("aria-expanded", "true");
        // Qonaqda hesab sətri link deyil — fokus «Daxil ol» lövhəsinə keçir
        Assert.True(await page.EvaluateAsync<bool>("() => document.activeElement.classList.contains('az-quick-tile')"));
        await Expect(page.Locator(".az-mnav-actions a[href='/login']")).ToBeVisibleAsync();

        // Esc bağlayır və fokusu açan düyməyə qaytarır
        await page.Keyboard.PressAsync("Escape");
        await Expect(html).Not.ToHaveClassAsync(MenuOpen);
        Assert.True(await page.EvaluateAsync<bool>("() => document.activeElement.classList.contains('az-tabbar-item')"));

        // «Kömək» açılan qrup yox, çip sətridir
        await menuTab.ClickAsync();
        var faq = page.Locator(".az-mnav-chips a[href='/faq']");
        await Expect(faq).ToBeVisibleAsync();

        await faq.ClickAsync();
        await page.WaitForURLAsync(url => new Uri(url).AbsolutePath == "/faq");
        await Expect(html).Not.ToHaveClassAsync(MenuOpen);
        await Expect(page.Locator("main h1")).ToContainTextAsync("Tez-tez verilən suallar");

        Assert.Empty(errors);
    }

    [Fact]
    public async Task Phone_Sheet_ShowsAccountQuickActionsAndCounts()
    {
        var page = await Fixture.NewPageAsync();
        var errors = CollectErrors(page);
        await page.SetViewportSizeAsync(390, 844);
        await LoginAsync(page, AppFixture.StudentEmail, AppFixture.StudentPassword, "/");

        await page.Locator(".az-tabbar-item[data-mnav-open]").ClickAsync();
        var nav = page.Locator("#azMobileNav");

        // Hesab sətri birbaşa profilə aparır və fokus ondadır
        await Expect(nav.Locator(".az-mnav-account")).ToHaveAttributeAsync("href", "/profile");
        Assert.True(await page.EvaluateAsync<bool>("() => document.activeElement.classList.contains('az-mnav-account')"));

        // Tez əməllər (dörd lövhə) və elanların sayı sətirdəki nişanda
        await Expect(nav.Locator(".az-mnav-quick a")).ToHaveCountAsync(4);
        await Expect(nav.Locator(".az-mnav-quick a[href='/announcements/new']")).ToBeVisibleAsync();
        await Expect(nav.Locator(".az-mnav-row[href='/announcements'] .n")).ToBeVisibleAsync();

        // Lövhədən keçid menyunu bağlayır
        await nav.Locator(".az-mnav-row[href='/cloud']").ClickAsync();
        await page.WaitForURLAsync(url => new Uri(url).AbsolutePath == "/cloud");
        await Expect(page.Locator("html")).Not.ToHaveClassAsync(MenuOpen);

        Assert.Empty(errors);
    }

    [Fact]
    public async Task Phone_Schedule_ShowsOneDay_AndArrowOpensNext()
    {
        var page = await Fixture.NewPageAsync();
        var errors = CollectErrors(page);
        await page.SetViewportSizeAsync(390, 844);
        await page.GotoAsync("/schedule?day=1");

        // Altı kart yerinə lentdən seçilmiş bir gün
        await Expect(page.Locator(".az-daystrip")).ToBeVisibleAsync();
        var visible = page.Locator(".az-days > .az-day:visible");
        await Expect(visible).ToHaveCountAsync(1);
        await Expect(visible).ToContainTextAsync("Bazar ertəsi");

        await page.Locator(".az-days > .az-day.is-on [data-day-next]").ClickAsync();
        await Expect(page.Locator(".az-days > .az-day:visible")).ToContainTextAsync("Çərşənbə axşamı");

        // Lentdən birbaşa seçim
        await page.Locator(".az-daystrip-day").Nth(4).ClickAsync();
        await Expect(page.Locator(".az-days > .az-day:visible")).ToContainTextAsync("Cümə");

        Assert.Empty(errors);
    }
}
