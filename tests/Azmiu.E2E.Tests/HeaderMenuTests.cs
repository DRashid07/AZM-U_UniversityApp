using System.Net.Http.Json;
using System.Text.RegularExpressions;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Azmiu.E2E.Tests;

/// <summary>
/// Başlıq menyusu: masaüstündə «Elanlar» açılan menyusu saylarla (UniAz üslubu, design/menyu),
/// telefonda isə sayt görünüşü (design/mobil-sayt): «Menyu» düyməsi, başlığın altından açılan sayt menyusu,
/// çörək qırıntısı və cədvəldə «Günə keç» linkləri.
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
    public async Task Phone_SiteMenu_OpensUnderHeader_NavigatesAndCloses()
    {
        var page = await Fixture.NewPageAsync();
        var errors = CollectErrors(page);
        await page.SetViewportSizeAsync(390, 844);
        await page.GotoAsync("/");

        var html = page.Locator("html");
        var burger = page.Locator(".az-burger");
        var nav = page.Locator("#azMobileNav");

        // Tətbiq üslubu yoxdur: alt zolaq yox, başlıqda «Menyu» yazılı düymə və qonaqda «Daxil ol»
        await Expect(page.Locator(".az-tabbar")).ToHaveCountAsync(0);
        await Expect(page.Locator(".az-topbar")).ToBeVisibleAsync();
        await Expect(burger).ToBeVisibleAsync();
        await Expect(burger.Locator(".az-burger-label")).ToHaveTextAsync("Menyu");
        await Expect(page.Locator(".az-header-login")).ToBeVisibleAsync();

        await burger.ClickAsync();
        await Expect(html).ToHaveClassAsync(MenuOpen);
        await Expect(burger).ToHaveAttributeAsync("aria-expanded", "true");
        // Fokus ilk bölmə linkindədir (axtarış sahəsində yox — klaviatura açılmasın)
        Assert.True(await page.EvaluateAsync<bool>("() => document.activeElement.classList.contains('az-sitenav-link')"));
        await Expect(nav.Locator(".az-sitenav-account.is-guest a[href='/login']")).ToBeVisibleAsync();

        // Menyu başlığın altından başlayır — üst zolaq və başlıq görünür qalır (açılış animasiyası transform-dadır, top-a baxılır)
        var gap = await page.EvaluateAsync<double>(
            "() => parseFloat(getComputedStyle(document.getElementById('azMobileNav')).top) - document.querySelector('.az-header').getBoundingClientRect().bottom");
        Assert.InRange(gap, -1, 1);

        // Esc bağlayır və fokusu «Menyu» düyməsinə qaytarır
        await page.Keyboard.PressAsync("Escape");
        await Expect(html).Not.ToHaveClassAsync(MenuOpen);
        Assert.True(await page.EvaluateAsync<bool>("() => document.activeElement.classList.contains('az-burger')"));

        // «Kömək» qrupu açılır, keçid menyunu bağlayır, daxili səhifədə çörək qırıntısı var
        await burger.ClickAsync();
        await nav.Locator("summary", new() { HasText = "Kömək" }).ClickAsync();
        var faq = nav.Locator(".az-sitenav-sub a[href='/faq']");
        await Expect(faq).ToBeVisibleAsync();

        await faq.ClickAsync();
        await page.WaitForURLAsync(url => new Uri(url).AbsolutePath == "/faq");
        await Expect(html).Not.ToHaveClassAsync(MenuOpen);
        await Expect(page.Locator("main h1")).ToContainTextAsync("Tez-tez verilən suallar");
        await Expect(page.Locator(".az-crumbs a[href='/']")).ToBeVisibleAsync();

        Assert.Empty(errors);
    }

    [Fact]
    public async Task Phone_SiteMenu_ShowsAccountAndCounts()
    {
        var page = await Fixture.NewPageAsync();
        var errors = CollectErrors(page);
        await page.SetViewportSizeAsync(390, 844);
        await LoginAsync(page, AppFixture.StudentEmail, AppFixture.StudentPassword, "/");

        await page.Locator(".az-burger").ClickAsync();
        var nav = page.Locator("#azMobileNav");

        // Hesab bloku: profil linki; elanların sayı «Elanlar» sətrində, qrup açılır
        await Expect(nav.Locator(".az-sitenav-account a[href='/profile']")).ToBeVisibleAsync();
        var announcements = nav.Locator("summary", new() { HasText = "Elanlar" });
        await Expect(announcements.Locator(".n")).ToBeVisibleAsync();
        await announcements.ClickAsync();
        await Expect(nav.Locator(".az-sitenav-sub a[href='/announcements/new']")).ToBeVisibleAsync();

        // Menyudan keçid onu bağlayır
        await nav.Locator(".az-sitenav-link[href='/cloud']").ClickAsync();
        await page.WaitForURLAsync(url => new Uri(url).AbsolutePath == "/cloud");
        await Expect(page.Locator("html")).Not.ToHaveClassAsync(MenuOpen);

        Assert.Empty(errors);
    }

    [Fact]
    public async Task Phone_Home_GuestFinder_OpensGroupSchedule()
    {
        var page = await Fixture.NewPageAsync();
        var errors = CollectErrors(page);
        await page.SetViewportSizeAsync(390, 844);
        await page.GotoAsync("/");

        // Qonağa «Qrupunun cədvəlini tap» — adi GET forması, /schedule?group=ID kanonik ünvana yazılır
        var finder = page.Locator(".az-finder");
        await Expect(finder).ToBeVisibleAsync();
        var select = finder.Locator("select[name='group']");
        var value = await select.Locator("option[value]:not([value=''])").First.GetAttributeAsync("value");
        await select.SelectOptionAsync(value!);
        await finder.Locator("button[type='submit']").ClickAsync();

        await page.WaitForURLAsync(url => new Uri(url).AbsolutePath.StartsWith("/schedule/", StringComparison.Ordinal));
        await Expect(page.Locator(".az-crumbs")).ToContainTextAsync("Dərs cədvəli");

        Assert.Empty(errors);
    }

    [Fact]
    public async Task Phone_Schedule_ShowsWholeWeek_AndJumpLinkScrollsToDay()
    {
        var page = await Fixture.NewPageAsync();
        var errors = CollectErrors(page);
        await page.SetViewportSizeAsync(390, 844);

        // Ən çox dərsi olan qrup — idxal testləri boş qruplar yaradır, ilk qrup boş ola bilər
        using (var api = Fixture.CreateApiClient())
        {
            var faculties = await api.GetFromJsonAsync<List<FacultyItem>>("api/academic/faculties");
            var busiest = faculties!.SelectMany(f => f.Groups).OrderByDescending(g => g.LessonCount).First().Id;
            await page.GotoAsync($"/schedule?group={busiest}");
        }

        // İnteraktiv səhifə serverə qoşulanda cədvəli bir anlıq skeletlə yenidən çəkir — qoşulma bitənə qədər gözlənilir
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        await Expect(page.Locator(".az-days > .az-skel")).ToHaveCountAsync(0);

        // Bir gün yox, bütün həftə alt-alta; günlər lenti və ‹ › oxları yoxdur
        var total = await page.Locator(".az-days > .az-day").CountAsync();
        Assert.True(total >= 5, $"Günlərin sayı: {total}");
        await Expect(page.Locator(".az-days > .az-day:visible")).ToHaveCountAsync(total);
        await Expect(page.Locator(".az-daystrip")).ToHaveCountAsync(0);

        var jump = page.Locator(".az-jump");
        await Expect(jump).ToBeVisibleAsync();

        // «Cümə» linki həmin günə sürüşdürür və işarələnir. Ünvan cədvəldə qalır: <base href="/"> səbəbindən
        // "#gun-5" ana səhifəyə apara bilərdi (ünvanın özünü Blazor kanonik slug-a yaza bilər — yalnız yol yoxlanılır)
        var friday = jump.Locator("a[href$='#gun-5']");
        await friday.ClickAsync();
        await Expect(friday).ToHaveAttributeAsync("aria-current", "location");
        Assert.StartsWith("/schedule", new Uri(page.Url).AbsolutePath, StringComparison.Ordinal);
        Assert.Equal("#gun-5", new Uri(page.Url).Fragment);

        var top = await page.EvaluateAsync<double>("() => document.getElementById('gun-5').getBoundingClientRect().top");
        Assert.InRange(top, 0, 200);

        Assert.Empty(errors);
    }

    private sealed record FacultyItem(int Id, List<GroupItem> Groups);

    private sealed record GroupItem(int Id, int LessonCount = 0);
}
