using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Azmiu.E2E.Tests;

/// <summary>
/// Ana səhifənin V7 kimi bölmələri: qonaq «Xidmətlər» yığınını, «Haqqımızda»nı və FAQ-ı görür, daxil olmuş tələbə
/// xidmətləri görmür. Admin «Sayt məzmunu»nda hero başlığını dəyişir və rəy əlavə edir — ana səhifə dərhal göstərir.
/// </summary>
[Collection("e2e")]
public class HomeContentTests : E2ETestBase
{
    public HomeContentTests(AppFixture fixture) : base(fixture) { }

    [Fact]
    public async Task Guest_SeesServicesAboutAndFaq_StudentDoesNotSeeServices()
    {
        var guest = await Fixture.NewPageAsync();
        var errors = CollectErrors(guest);
        await guest.GotoAsync("/");

        await Expect(guest.Locator(".az-svc-card")).ToHaveCountAsync(5);
        await Expect(guest.Locator(".az-svc-card").Last).ToContainTextAsync("Bildirişlər");
        await Expect(guest.Locator(".az-about h2")).ToBeVisibleAsync();
        await Expect(guest.Locator(".az-stat").First).ToContainTextAsync("fakültə");
        await Expect(guest.Locator(".az-hfaq details.az-faq-item").First).ToHaveAttributeAsync("open", "");
        // Rəy əvvəlcədən yazılmır — admin əlavə edənə qədər bölmə yoxdur.
        await Expect(guest.Locator(".az-quotes")).ToHaveCountAsync(0);

        var student = await Fixture.NewPageAsync();
        await LoginAsync(student, AppFixture.StudentEmail, AppFixture.StudentPassword, "/");
        await Expect(student.Locator(".az-about")).ToBeVisibleAsync();
        await Expect(student.Locator(".az-svc")).ToHaveCountAsync(0);

        Assert.Empty(errors);
    }

    [Fact]
    public async Task Admin_ChangesHeroTitle_AndAddsTestimonial_HomeShowsThemAtOnce()
    {
        using var api = await AdminApiAsync();
        var original = (await api.GetFromJsonAsync<JsonElement>("api/site-content")).GetProperty("texts");
        var title = "E2E başlığı " + Guid.NewGuid().ToString("N")[..6];
        var author = "E2E Tələbə " + Guid.NewGuid().ToString("N")[..6];

        try
        {
            var page = await Fixture.NewPageAsync();
            var errors = CollectErrors(page);
            await LoginAsync(page, AppFixture.AdminEmail, AppFixture.AdminPassword, "/admin?tab=sitecontent");

            var hero = page.Locator(".az-site-group").First;
            var titleInput = hero.GetByLabel("Başlıq", new() { Exact = true });
            await Expect(titleInput).ToBeEnabledAsync();
            await titleInput.FillAsync(title);
            await page.GetByRole(AriaRole.Button, new() { Name = "Mətnləri yadda saxla" }).ClickAsync();
            await Expect(page.Locator(".az-alert.ok")).ToContainTextAsync("Mətnlər yadda saxlanıldı");

            await page.Locator(".az-site-tabs .az-tab", new() { HasText = "Rəylər" }).ClickAsync();
            await page.GetByRole(AriaRole.Button, new() { Name = "Yeni rəy" }).ClickAsync();
            var form = page.Locator("form.az-site-form");
            await form.GetByLabel("Ad, soyad").FillAsync(author);
            await form.GetByLabel("Kimdir").FillAsync("MM-26-1 qrupunun tələbəsi");
            await form.GetByLabel("Rəy", new() { Exact = true }).FillAsync("Cədvəl telefonumun təqvimində özü yenilənir.");
            await form.GetByRole(AriaRole.Button, new() { Name = "Yadda saxla" }).ClickAsync();
            await Expect(page.Locator(".az-site-row", new() { HasText = author })).ToBeVisibleAsync();

            var guest = await Fixture.NewPageAsync();
            await guest.GotoAsync("/");
            await Expect(guest.Locator(".az-hero-text h1")).ToHaveTextAsync(title);
            await Expect(guest.Locator(".az-quote", new() { HasText = author })).ToContainTextAsync("MM-26-1 qrupunun tələbəsi");

            Assert.Empty(errors);
        }
        finally
        {
            // Başqa testlər standart ana səhifəni görsün.
            using (await api.PutAsJsonAsync("api/site-content/texts", original)) { }
            var content = await api.GetFromJsonAsync<JsonElement>("api/site-content");
            foreach (var item in content.GetProperty("testimonials").EnumerateArray())
            {
                if (item.GetProperty("authorName").GetString() == author)
                    using (await api.DeleteAsync($"api/site-content/testimonials/{item.GetProperty("id").GetInt32()}")) { }
            }
        }
    }

    private async Task<HttpClient> AdminApiAsync()
    {
        var api = Fixture.CreateApiClient();
        using var login = await api.PostAsJsonAsync("api/auth/login", new { email = AppFixture.AdminEmail, password = AppFixture.AdminPassword });
        login.EnsureSuccessStatusCode();
        var token = (await login.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("accessToken").GetString();
        api.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return api;
    }
}
