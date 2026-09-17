using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Azmiu.E2E.Tests;

[Collection("e2e")]
public class AdminTests : E2ETestBase
{
    public AdminTests(AppFixture fixture) : base(fixture) { }

    /// <summary>
    /// Boş bazada (produksiyada demo məlumat yoxdur) ilk addım budur: fakültə → qrup → qeydiyyat mümkün olur.
    /// </summary>
    [Fact]
    public async Task Admin_CreatesFacultyAndGroup_ThenTheyAppearInRegistration()
    {
        var page = await Fixture.NewPageAsync();
        page.Dialog += (_, dialog) => _ = dialog.AcceptAsync();

        await LoginAsync(page, AppFixture.AdminEmail, AppFixture.AdminPassword, "/admin?tab=groups");

        var facultyName = "Sınaq fakültəsi " + Guid.NewGuid().ToString("N")[..5];
        var groupCode = "SN-" + Random.Shared.Next(100, 999);
        var facultyInput = page.Locator("input[placeholder='İnşaat fakültəsi']");
        var facultyCard = page.Locator(".az-card-h h2", new() { HasText = facultyName });

        // Düymələr səhifə interaktiv olana qədər sönülüdür — Playwright onların açılmasını gözləyir.
        await facultyInput.FillAsync(facultyName);
        await page.GetByRole(AriaRole.Button, new() { Name = "Fakültə yarat" }).ClickAsync();
        await Expect(facultyCard).ToBeVisibleAsync();

        await page.Locator(".az-group-form select").SelectOptionAsync(new SelectOptionValue { Label = facultyName });
        await page.Locator("input[placeholder='İT-26-3']").FillAsync(groupCode);
        await page.GetByRole(AriaRole.Button, new() { Name = "Qrup yarat" }).ClickAsync();
        await Expect(page.Locator("td b", new() { HasText = groupCode })).ToBeVisibleAsync();

        // Qeydiyyat forması qrup seçimi tələb edir — yeni qrup orada görünməlidir.
        var registration = await Fixture.NewPageAsync();
        await registration.GotoAsync("/register");
        await Expect(registration.Locator("select[name='groupId'] option", new() { HasText = groupCode })).ToHaveCountAsync(1);

        // Təmizlik: qrupu olan fakültə silinmir.
        await page.Locator("tr", new() { HasText = groupCode }).Locator("button[aria-label='Qrupu sil']").ClickAsync();
        await Expect(page.Locator("td b", new() { HasText = groupCode })).ToHaveCountAsync(0);
        await page.Locator("section", new() { HasText = facultyName }).Locator("button[aria-label='Fakültəni sil']").ClickAsync();
        await Expect(facultyCard).ToHaveCountAsync(0);

        // Hər dörd əməliyyat audit jurnalında iz qoyub.
        await page.GetByRole(AriaRole.Button, new() { Name = "Audit jurnalı" }).ClickAsync();
        await Expect(page.Locator("tr", new() { HasText = facultyName }).Filter(new() { HasText = "Fakültə yaradıldı" })).ToBeVisibleAsync();
        await Expect(page.Locator("tr", new() { HasText = facultyName }).Filter(new() { HasText = "Fakültə silindi" })).ToBeVisibleAsync();
        await Expect(page.Locator("tr", new() { HasText = groupCode }).Filter(new() { HasText = "Qrup yaradıldı" })).ToBeVisibleAsync();

        // Filtr yalnız seçilmiş əməliyyatı saxlayır.
        await page.Locator(".az-admin-head-tools select").SelectOptionAsync(new SelectOptionValue { Label = "Qrup silindi" });
        await Expect(page.Locator("tr", new() { HasText = groupCode }).Filter(new() { HasText = "Qrup silindi" })).ToBeVisibleAsync();
        await Expect(page.Locator("tr").Filter(new() { HasText = "Fakültə yaradıldı" })).ToHaveCountAsync(0);
    }
}
