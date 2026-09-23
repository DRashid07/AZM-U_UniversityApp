using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Azmiu.E2E.Tests;

/// <summary>
/// Səhifələr arası keçid (design/kecidler, C): klikə dərhal cavab (irəliləmə xətti), brauzerin View Transition-u,
/// irəli/geri istiqaməti və elan başlığının paylaşılan element olması. «Hərəkəti azalt»da keçid animasiyası yoxdur.
/// Animasiyanı brauzer özü edir və yüklü maşında headless Chromium onu arabir atlayır (keçid yenə olur, sadəcə
/// animasiyasız) — ona görə animasiya «ən azı bir cəhddə» gözlənilir, istiqamət isə heç vaxt səhv olmamalıdır.
/// </summary>
[Collection("e2e")]
public class TransitionTests : E2ETestBase
{
    // Yeni səhifə göstəriləndə keçid oldumu və istiqamət nə idi (App.razor-dakı skriptin data-vt-dir-i).
    // Animasiya BİTƏNDƏ yazılır: animasiya gedərkən növbəti keçiddə brauzer yeni keçid başlatmır.
    private const string RecordReveal = @"window.addEventListener('pagereveal', function (e) {
        var save = function (value) { try { sessionStorage.setItem('__vt', value); } catch (err) { } };
        var vt = e.viewTransition;
        if (!vt) { save('none'); return; }
        var dir = null;
        vt.ready.then(function () { dir = document.documentElement.getAttribute('data-vt-dir') || '?'; }, function () { dir = 'skipped'; });
        vt.finished.then(function () { save(dir); }, function () { save('skipped'); });
    });";

    public TransitionTests(AppFixture fixture) : base(fixture) { }

    // İnsan kimi: səhifə çəkilib, açılış animasiyaları bitib (sonsuz animasiyalar — skelet, «indi» nöqtəsi — gözlənilmir)
    private static Task SettledAsync(IPage page) =>
        page.EvaluateAsync(@"async () => {
            await new Promise(r => requestAnimationFrame(() => requestAnimationFrame(r)));
            await Promise.all(document.getAnimations()
                .filter(a => a.effect && a.effect.getTiming().iterations !== Infinity)
                .map(a => a.finished.catch(() => { })));
        }");

    /// <summary>Klikdən əvvəl təmizlənmiş nəticəni gözləyir: forward / back / none / skipped.</summary>
    private static async Task<string?> RevealAsync(IPage page)
    {
        for (var i = 0; i < 60; i++)
        {
            if (await page.EvaluateAsync<string?>("() => sessionStorage.getItem('__vt')") is { } value)
                return value;
            await Task.Delay(50);
        }
        return null;
    }

    [Fact]
    public async Task LinkClick_ShowsProgressAtOnce_AndPagesChangeWithViewTransition()
    {
        var page = await Fixture.NewPageAsync();
        var errors = CollectErrors(page);
        await page.AddInitScriptAsync(RecordReveal);

        // 1. Ana səhifə → elanlar: xətt klik anında yanır (server cavabından əvvəl), keçid irəli istiqamətdədir.
        //    Klik səhifənin içindədir — hover-da ön yüklənən səhifə o qədər tez gəlir ki, xətti kənardan tutmaq olmur.
        var forward = new List<string?>();
        for (var attempt = 0; attempt < 3 && !forward.Contains("forward"); attempt++)
        {
            await page.GotoAsync("/");
            await SettledAsync(page);
            var progressOn = await page.EvaluateAsync<bool>(@"() => {
                sessionStorage.removeItem('__vt');
                document.querySelector(""main .az-hero-actions a[href='/announcements']"").click();
                return document.querySelector('.az-progress').classList.contains('is-on');
            }");
            Assert.True(progressOn);
            await page.WaitForURLAsync(url => new Uri(url).AbsolutePath == "/announcements");
            forward.Add(await RevealAsync(page));
        }
        Assert.Contains("forward", forward);
        Assert.DoesNotContain("back", forward);

        // 2. Elan kartı → elan: klik anında kartın başlığı paylaşılan adı alır, elan səhifəsinin başlığında eyni ad var —
        //    başlıq kartdan səhifəyə «uçur». Keçid olubsa, istiqaməti irəlidir.
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        await SettledAsync(page);
        var href = await page.Locator("main .az-feed a.az-ann").First.GetAttributeAsync("href");
        var cardName = await page.EvaluateAsync<string>(@"() => {
            sessionStorage.removeItem('__vt');
            const card = document.querySelector('main .az-feed a.az-ann');
            card.click();
            return getComputedStyle(card.querySelector('.az-ann-title')).viewTransitionName;
        }");
        Assert.Equal("az-ann-title", cardName);
        await page.WaitForURLAsync(url => new Uri(url).AbsolutePath == href);
        Assert.Contains(await RevealAsync(page), new[] { "forward", "none" });
        Assert.Equal("az-ann-title", await page.EvaluateAsync<string>(
            "() => getComputedStyle(document.querySelector('.az-vt-title')).viewTransitionName"));

        // 3. Brauzerin «geri» düyməsi: keçid olubsa, məzmun soldan gəlir (geri-keşdən bərpada brauzer keçid etməyə də bilər)
        await SettledAsync(page);
        await page.EvaluateAsync("() => sessionStorage.removeItem('__vt')");
        await page.GoBackAsync();
        await page.WaitForURLAsync(url => new Uri(url).AbsolutePath == "/announcements");
        Assert.Contains(await RevealAsync(page), new[] { "back", "none" });

        Assert.Empty(errors);
    }

    [Fact]
    public async Task ReducedMotion_HasNoTransition_ButNavigationWorks()
    {
        var page = await Fixture.NewPageAsync();
        var errors = CollectErrors(page);
        await page.EmulateMediaAsync(new PageEmulateMediaOptions { ReducedMotion = ReducedMotion.Reduce });
        await page.AddInitScriptAsync(RecordReveal);
        await page.GotoAsync("/");
        await SettledAsync(page);

        await page.EvaluateAsync("() => sessionStorage.removeItem('__vt')");
        await page.Locator(".az-hero-actions a[href='/announcements']").ClickAsync();
        await page.WaitForURLAsync(url => new Uri(url).AbsolutePath == "/announcements");
        Assert.Equal("none", await RevealAsync(page));
        await Expect(page.Locator("main h1")).ToContainTextAsync("Elanlar");

        Assert.Empty(errors);
    }
}
