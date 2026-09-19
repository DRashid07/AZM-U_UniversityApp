using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Azmiu.E2E.Tests;

/// <summary>
/// Cədvəlin «kimin» olduğu: qrupu silinmiş tələbə qrupunu özü seçir (cookie köhnə qrupu saxlasa belə),
/// müəllim isə öz dərslərini bütün qruplardan bir yerdə görür. Admin bayram günlərini idarə edir.
/// </summary>
[Collection("e2e")]
public class ScheduleOwnershipTests : E2ETestBase
{
    public ScheduleOwnershipTests(AppFixture fixture) : base(fixture) { }

    [Fact]
    public async Task StudentOfDeletedGroup_ChoosesNewGroup_AndScheduleReturns()
    {
        const string password = "Sinaq12345";
        var email = await Fixture.RegisterConfirmedStudentAsync(password);

        var page = await Fixture.NewPageAsync();
        var errors = CollectErrors(page);
        await LoginAsync(page, email, password);

        // Admin qrupu sildi: bazada qrup boşdur, cookie-də isə köhnə qrup qalıb.
        await Fixture.ClearStudentGroupAsync(email);

        await page.GotoAsync("/");
        var alert = page.Locator(".az-group-missing");
        await Expect(alert).ToBeVisibleAsync();
        await Expect(page.Locator(".az-today")).ToHaveCountAsync(0);

        await alert.Locator("a[href='/choose-group']").ClickAsync();
        await page.WaitForURLAsync(url => new Uri(url).AbsolutePath == "/choose-group");

        var select = page.Locator("select[name='groupId']");
        await select.SelectOptionAsync(new SelectOptionValue { Index = 2 });
        var label = await select.Locator("option:checked").InnerTextAsync();
        var code = label.Split(" — ")[0].Trim();

        await page.Locator("form[action='/account/group'] button[type='submit']").ClickAsync();
        await page.WaitForURLAsync(url => new Uri(url).AbsolutePath == "/schedule");

        await Expect(page.Locator(".az-alert.ok")).ToContainTextAsync("Qrupun yadda saxlandı");
        await Expect(page.Locator(".az-sched-title h1")).ToHaveTextAsync(code);
        await Expect(page.Locator(".az-group-missing")).ToHaveCountAsync(0);

        // İkinci dəfə seçmək olmur — səhifə cari qrupu göstərir.
        await page.GotoAsync("/choose-group");
        await Expect(page.Locator(".az-auth-card .az-alert.ok")).ToContainTextAsync(code);
        await Expect(page.Locator("form[action='/account/group']")).ToHaveCountAsync(0);

        Assert.Empty(errors);
    }

    [Fact]
    public async Task Teacher_SeesOwnLessonsAcrossGroups_AndCanBrowseGroups()
    {
        var page = await Fixture.NewPageAsync();
        var errors = CollectErrors(page);
        await LoginAsync(page, AppFixture.TeacherEmail, AppFixture.TeacherPassword, "/schedule");

        await Expect(page.Locator(".az-sched-title h1")).ToHaveTextAsync("Mənim cədvəlim");

        // Demo: İT qruplarının «Ali riyaziyyat» dərsləri demo müəllimə bağlıdır — hər dərsdə qrup kodu yazılır.
        var all = page.Locator(".az-week-tabs .az-tab", new() { HasText = "Hamısı" });
        await all.ClickAsync();
        // Siyahı eyni render-də yenilənir — tab seçilməmiş sayılsa, köhnə (bu həftənin) dərsləri sayılırdı.
        await Expect(all).ToHaveAttributeAsync("aria-pressed", "true");
        var lessons = page.Locator(".az-lesson", new() { HasText = "Ali riyaziyyat" });
        await Expect(lessons.First).ToBeVisibleAsync();
        await Expect(lessons.First.Locator(".az-lesson-groups")).ToContainTextAsync("İT-");
        Assert.Equal(await page.Locator(".az-days .az-lesson").CountAsync(), await lessons.CountAsync());

        // Qrup seçəndə həmin qrupun cədvəli açılır, «Mənim cədvəlim» düyməsi geri qaytarır.
        await page.Locator(".az-sched-tools select").Nth(1).SelectOptionAsync(new SelectOptionValue { Index = 1 });
        await Expect(page.Locator(".az-sched-title h1")).Not.ToHaveTextAsync("Mənim cədvəlim");
        await page.GetByRole(AriaRole.Button, new() { Name = "Mənim cədvəlim" }).ClickAsync();
        await Expect(page.Locator(".az-sched-title h1")).ToHaveTextAsync("Mənim cədvəlim");

        Assert.Empty(errors);
    }

    [Fact]
    public async Task Admin_AddsAndRemovesHoliday()
    {
        var page = await Fixture.NewPageAsync();
        page.Dialog += (_, dialog) => _ = dialog.AcceptAsync();
        await LoginAsync(page, AppFixture.AdminEmail, AppFixture.AdminPassword, "/admin?tab=semester");

        var card = page.Locator("section.az-card", new() { Has = page.Locator("h2", new() { HasText = "Bayram və qeyri-iş günləri" }) });
        var name = "E2E bayramı " + Guid.NewGuid().ToString("N")[..5];

        await card.Locator("input[placeholder='Novruz bayramı']").FillAsync(name);
        await card.Locator("input[type='date']").Nth(0).FillAsync("2026-12-08");
        await card.GetByRole(AriaRole.Button, new() { Name = "Əlavə et" }).ClickAsync();

        var row = card.Locator("tr", new() { HasText = name });
        await Expect(row).ToBeVisibleAsync();
        await Expect(row).ToContainTextAsync("8 dekabr 2026");

        // Önizləmədə bayramın düşdüyü həftə işarələnir.
        await Expect(page.Locator(".az-timeline-note", new() { HasText = name })).ToBeVisibleAsync();

        await row.Locator("button[aria-label='Qeydi sil']").ClickAsync();
        await Expect(row).ToHaveCountAsync(0);
    }
}
