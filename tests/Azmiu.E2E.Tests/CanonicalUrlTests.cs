using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Azmiu.E2E.Tests;

/// <summary>
/// Ünvan qaydaları (V7 kimi): kanonik ünvan slug-lıdır — <c>/schedule/it-26-1</c>, <c>/announcements/payiz-…</c>.
/// Köhnə id-li ünvanlar açılır və ünvan sətri kanonik formaya yazılır.
/// </summary>
[Collection("e2e")]
public class CanonicalUrlTests : E2ETestBase
{
    public CanonicalUrlTests(AppFixture fixture) : base(fixture) { }

    [Fact]
    public async Task Schedule_UsesGroupSlug_AndRewritesOldQueryUrl()
    {
        using var api = Fixture.CreateApiClient();
        var faculties = await api.GetFromJsonAsync<JsonElement>("api/academic/faculties");
        var group = faculties.EnumerateArray()
            .SelectMany(f => f.GetProperty("groups").EnumerateArray())
            .First();
        var groupId = group.GetProperty("id").GetInt32();
        var code = group.GetProperty("code").GetString()!;
        var slug = code.ToLowerInvariant().Replace("İ", "i").Replace("ı", "i").Replace("ə", "e");

        var page = await Fixture.NewPageAsync();
        var errors = CollectErrors(page);

        // Kanonik ünvan birbaşa açılır.
        await page.GotoAsync($"/schedule/{slug}");
        await Expect(page.Locator(".az-sched-title h1")).ToHaveTextAsync(code);

        // Köhnə ünvan da işləyir, sonra ünvan sətri kanonik formaya yazılır.
        await page.GotoAsync($"/schedule?group={groupId}");
        await Expect(page.Locator(".az-sched-title h1")).ToHaveTextAsync(code);
        await page.WaitForURLAsync(url => new Uri(url).AbsolutePath == $"/schedule/{slug}");

        Assert.Empty(errors);
    }

    [Fact]
    public async Task Announcement_OpensWithSlug_AndOldIdUrlRewrites()
    {
        using var api = Fixture.CreateApiClient();
        var list = await api.GetFromJsonAsync<JsonElement>("api/announcements?page=1&pageSize=1");
        var item = list.GetProperty("items").EnumerateArray().First();
        var id = item.GetProperty("id").GetInt32();
        var slug = item.GetProperty("slug").GetString()!;
        Assert.Matches("^[a-z0-9-]+$", slug);

        var page = await Fixture.NewPageAsync();
        var errors = CollectErrors(page);

        // Siyahıdakı kart kanonik ünvana aparır.
        await page.GotoAsync("/announcements");
        await page.Locator($".az-feed a[href='/announcements/{slug}']").First.ClickAsync();
        await page.WaitForURLAsync(url => new Uri(url).AbsolutePath == $"/announcements/{slug}");
        await Expect(page.Locator("main h1")).ToBeVisibleAsync();

        // Köhnə id-li link açılır və kanonikə yazılır.
        await page.GotoAsync($"/announcements/{id}");
        await page.WaitForURLAsync(url => new Uri(url).AbsolutePath == $"/announcements/{slug}");
        await Expect(page.Locator("link[rel='canonical']")).ToHaveAttributeAsync("href", new Regex($"/announcements/{slug}$"));

        Assert.Empty(errors);
    }
}
