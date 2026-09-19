using System.Net.Http.Json;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Azmiu.E2E.Tests;

/// <summary>
/// Hesabın həyat dövrü: profildə şifrə dəyişmək (sessiya qalır), admin təsdiqi və bildiriş zəngi,
/// elana şikayət və adminin qərarı.
/// </summary>
[Collection("e2e")]
public class AccountTests : E2ETestBase
{
    public AccountTests(AppFixture fixture) : base(fixture) { }

    [Fact]
    public async Task Student_ChangesPasswordInProfile_StaysSignedIn_AndSignsInWithNewPassword()
    {
        const string oldPassword = "Kohne12345";
        const string newPassword = "Yeni12345A";
        var email = await Fixture.RegisterConfirmedStudentAsync(oldPassword, universityEmail: true);

        var page = await Fixture.NewPageAsync();
        var errors = CollectErrors(page);
        await LoginAsync(page, email, oldPassword, "/profile");

        await Expect(page.Locator(".az-profile-hero h1")).ToHaveTextAsync("Sınaq Tələbə");
        await Expect(page.Locator(".az-profile-hero")).ToContainTextAsync("Təsdiqlənib");

        var card = page.Locator("form.az-card", new() { Has = page.Locator("h2", new() { HasText = "Şifrə" }) });
        var inputs = card.Locator("input[type='password']");
        await inputs.Nth(0).FillAsync(oldPassword);
        await inputs.Nth(1).FillAsync(newPassword);
        await inputs.Nth(2).FillAsync(newPassword);
        await card.GetByRole(AriaRole.Button, new() { Name = "Şifrəni dəyiş" }).ClickAsync();
        await Expect(card.Locator(".az-alert.ok")).ToContainTextAsync("Şifrə dəyişdirildi");

        // Tam yükləmə: BFF sessiyası yeni tokenlərlə davam edir, köhnə refresh token-in ləğvi onu bağlamır.
        await page.GotoAsync("/profile");
        await Expect(page.Locator(".az-profile-hero h1")).ToHaveTextAsync("Sınaq Tələbə");
        await page.GotoAsync("/notifications");
        await Expect(page.Locator(".az-notifications h1")).ToHaveTextAsync("Bildirişlər");

        await LogoutAsync(page);
        var rejected = await SubmitLoginAsync(page, email, oldPassword);
        Assert.Equal("/login", rejected.AbsolutePath);
        await LoginAsync(page, email, newPassword, "/profile");
        await Expect(page.Locator(".az-profile-hero h1")).ToHaveTextAsync("Sınaq Tələbə");

        Assert.Empty(errors);
    }

    [Fact]
    public async Task PendingStudent_IsApprovedByAdmin_AndSeesNotificationInBell()
    {
        const string password = "Gozle12345";
        var email = await Fixture.RegisterConfirmedStudentAsync(password);

        var student = await Fixture.NewPageAsync();
        var errors = CollectErrors(student);
        await LoginAsync(student, email, password);

        await student.GotoAsync("/");
        await Expect(student.Locator(".az-pending-approval")).ToBeVisibleAsync();
        await Expect(student.Locator(".az-bell-count")).ToHaveCountAsync(0);

        var admin = await Fixture.NewPageAsync();
        await LoginAsync(admin, AppFixture.AdminEmail, AppFixture.AdminPassword, "/admin?tab=users");
        await Expect(admin.Locator(".az-admin-nav-item.is-on")).ToContainTextAsync("İstifadəçilər");

        await admin.Locator(".az-users-tools .az-tab", new() { HasText = "Təsdiq gözləyənlər" }).ClickAsync();
        await admin.Locator(".az-users-tools input[type='search']").FillAsync(email);
        await admin.Locator(".az-users-tools .az-search button[type='submit']").ClickAsync();

        var row = admin.Locator(".az-users-table tbody tr", new() { HasText = email });
        await Expect(row).ToHaveCountAsync(1);
        await Expect(row).ToContainTextAsync("Təsdiq gözləyir");
        await row.Locator("button[aria-label='Təsdiqlə']").ClickAsync();
        await Expect(admin.Locator(".az-admin-main .az-alert.ok", new() { HasText = "təsdiqləndi" })).ToBeVisibleAsync();

        // Tələbədə xəbərdarlıq itir, zəngdə bir oxunmamış bildiriş görünür.
        await student.GotoAsync("/");
        await Expect(student.Locator(".az-pending-approval")).ToHaveCountAsync(0);
        await Expect(student.Locator(".az-bell-count")).ToHaveTextAsync("1");

        await student.Locator(".az-bell").ClickAsync();
        await student.WaitForURLAsync(url => new Uri(url).AbsolutePath == "/notifications");
        var notice = student.Locator(".az-notice.is-unread", new() { HasText = "Hesabınız təsdiqləndi" });
        await Expect(notice).ToHaveCountAsync(1);

        // «Hamısını oxunmuş et» — başlıqdakı zəngin rəqəmi də səhifəni yeniləmədən itir.
        await student.GetByRole(AriaRole.Button, new() { Name = "Hamısını oxunmuş et" }).ClickAsync();
        await Expect(student.Locator(".az-notice.is-unread")).ToHaveCountAsync(0);
        await Expect(student.Locator(".az-bell-count")).ToHaveCountAsync(0);

        // Bildirişə klik keçidə aparır.
        await student.Locator(".az-notice", new() { HasText = "Hesabınız təsdiqləndi" }).Locator(".az-notice-body").ClickAsync();
        await student.WaitForURLAsync(url => new Uri(url).AbsolutePath == "/cloud");
        await student.GotoAsync("/notifications");
        await Expect(student.Locator(".az-notice.is-unread")).ToHaveCountAsync(0);
        await Expect(student.Locator(".az-bell-count")).ToHaveCountAsync(0);

        Assert.Empty(errors);
    }

    [Fact]
    public async Task Student_ReportsAnnouncement_AdminDismisses_AndReporterIsNotified()
    {
        const string password = "Sikayet123";
        var email = await Fixture.RegisterConfirmedStudentAsync(password, universityEmail: true);

        using var api = Fixture.CreateApiClient();
        var feed = await api.GetFromJsonAsync<AnnouncementPage>("api/announcements?pageSize=1");
        var announcement = Assert.Single(feed!.Items);

        var student = await Fixture.NewPageAsync();
        var errors = CollectErrors(student);
        await LoginAsync(student, email, password, $"/announcements/{announcement.Id}");

        await student.Locator(".az-report-open").ClickAsync();
        var form = student.Locator(".az-report-form");
        await form.GetByRole(AriaRole.Radio, new() { Name = "Reklam" }).ClickAsync();
        await Expect(form.GetByRole(AriaRole.Radio, new() { Name = "Reklam" })).ToHaveAttributeAsync("aria-checked", "true");
        await form.Locator("textarea").FillAsync("E2E: elan reklam kimi görünür.");
        await form.GetByRole(AriaRole.Button, new() { Name = "Göndər" }).ClickAsync();
        await Expect(student.Locator(".az-report-done")).ToBeVisibleAsync();

        var admin = await Fixture.NewPageAsync();
        admin.Dialog += (_, dialog) => _ = dialog.AcceptAsync("Elan qaydalara uyğundur.");
        await LoginAsync(admin, AppFixture.AdminEmail, AppFixture.AdminPassword, "/admin?tab=reports");

        var item = admin.Locator(".az-report-item.is-open", new() { HasText = "E2E: elan reklam kimi görünür." });
        await Expect(item).ToContainTextAsync(announcement.Title);
        await Expect(item).ToContainTextAsync("Reklam");
        await item.GetByRole(AriaRole.Button, new() { Name = "Rədd et — pozuntu yoxdur" }).ClickAsync();
        await Expect(item).ToHaveCountAsync(0);

        // Elan yerində qalır, şikayətçi qərarı bildirişdə görür.
        await student.GotoAsync("/notifications");
        var notice = student.Locator(".az-notice", new() { HasText = "Şikayətinizə baxıldı" });
        await Expect(notice).ToContainTextAsync(announcement.Title);
        await Expect(notice).ToContainTextAsync("Elan qaydalara uyğundur.");

        using var detail = await api.GetAsync($"api/announcements/{announcement.Id}");
        detail.EnsureSuccessStatusCode();

        Assert.Empty(errors);
    }

    private sealed record AnnouncementPage(List<AnnouncementItem> Items);

    private sealed record AnnouncementItem(int Id, string Title);
}
