using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Azmiu.E2E.Tests;

/// <summary>
/// Cədvəlin ixracı və çapı, elanın müddəti və şəkli, link önizləməsi, əlaqə forması, otaq toqquşması və
/// açıq səhifələr (məxfilik, FAQ, PWA, öz serverindən gələn ikonlar).
/// </summary>
[Collection("e2e")]
public partial class PortalFeatureTests : E2ETestBase
{
    public PortalFeatureTests(AppFixture fixture) : base(fixture) { }

    /// <summary>1×1 PNG — brauzer onu kiçildib JPEG kimi göndərir.</summary>
    private static readonly byte[] TinyPng = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==");

    [Fact]
    public async Task GroupSchedule_ExportsCalendarAndPdf_AndPrintsWithoutSiteChrome()
    {
        var groupId = await BusiestGroupAsync();
        var page = await Fixture.NewPageAsync();
        var errors = CollectErrors(page);

        await page.GotoAsync($"/schedule?group={groupId}");
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);

        // Təqvim menyusu: abunə (webcal), Google Təqvim və bir dəfəlik .ics — hamısı eyni qrupun ünvanıdır.
        await page.Locator("[data-dropdown='#azCalendarMenu']").ClickAsync();
        var menu = page.Locator("#azCalendarMenu");
        await Expect(menu.Locator("a[href^='webcal://']"))
            .ToHaveAttributeAsync("href", new Regex($@"^webcal://127\.0\.0\.1:5397/calendar/groups/{groupId}\.ics$"));
        await Expect(menu.Locator("a[href*='calendar.google.com']"))
            .ToHaveAttributeAsync("href", new Regex("cid=webcal%3A%2F%2F"));

        var ics = await page.APIRequest.GetAsync($"/calendar/groups/{groupId}.ics");
        Assert.Equal(200, ics.Status);
        Assert.StartsWith("text/calendar", ics.Headers["content-type"]);
        var calendar = await ics.TextAsync();
        Assert.StartsWith("BEGIN:VCALENDAR\r\n", calendar);
        Assert.Contains("BEGIN:VTIMEZONE\r\nTZID:Asia/Baku", calendar);
        Assert.Matches(@"RRULE:FREQ=WEEKLY;INTERVAL=[12];UNTIL=\d{8}T\d{6}Z", calendar);
        Assert.EndsWith("END:VCALENDAR\r\n", calendar);

        // PDF yükləmə linki — fayl adı qrupun kodundan (ASCII), məzmun həqiqi PDF-dir.
        var download = await page.RunAndWaitForDownloadAsync(() => page.Locator("a[href^='/schedule/pdf/']").ClickAsync());
        Assert.Matches(@"^cedvel-[a-z0-9-]+\.pdf$", download.SuggestedFilename);
        var pdf = await File.ReadAllBytesAsync((await download.PathAsync())!);
        Assert.Equal("%PDF", System.Text.Encoding.ASCII.GetString(pdf, 0, 4));

        // Çap: sayt başlığı, footer və düymələr gizlənir, hansı həftənin çap olunduğu yazılır.
        await page.Keyboard.PressAsync("Escape");
        await page.EmulateMediaAsync(new() { Media = Media.Print });
        await Expect(page.Locator("header.az-header")).ToBeHiddenAsync();
        await Expect(page.Locator(".az-sched-export")).ToBeHiddenAsync();
        await Expect(page.Locator(".az-print-scope")).ToBeVisibleAsync();
        await Expect(page.Locator(".az-day").First).ToBeVisibleAsync();

        Assert.Empty(errors);
    }

    [Fact]
    public async Task Student_PostsAnnouncementWithImageAndLifetime_LinkPreviewShowsTheImage()
    {
        var email = await Fixture.RegisterConfirmedStudentAsync("E2eParol123", universityEmail: true);
        var imagePath = Path.Combine(Path.GetTempPath(), $"azmiu-e2e-{Guid.NewGuid():N}.png");
        await File.WriteAllBytesAsync(imagePath, TinyPng);

        try
        {
            var page = await Fixture.NewPageAsync();
            var errors = CollectErrors(page);
            await LoginAsync(page, email, "E2eParol123", "/announcements/new");
            await Expect(page.Locator("fieldset.az-fieldset")).ToBeEnabledAsync();

            var title = $"E2E açar dəsti tapılıb {Random.Shared.Next(1000, 9999)}";
            await page.Locator("input.az-input[maxlength='150']").FillAsync(title);
            await page.Locator("textarea.az-textarea").FillAsync("II korpusun foyesində açar dəsti tapılıb. Sahibi tədris şöbəsinə yaxınlaşa bilər.");

            // Standart müddət 1 aydır; 1 həftə seçilir.
            await Expect(page.GetByRole(AriaRole.Radio, new() { Name = "1 ay" })).ToHaveAttributeAsync("aria-checked", "true");
            await page.GetByRole(AriaRole.Radio, new() { Name = "1 həftə" }).ClickAsync();
            await Expect(page.Locator(".az-chips[aria-label='Elanın müddəti'] + .az-hint")).ToContainTextAsync("Son gün:");

            await SelectImageAsync(page, imagePath);
            await Expect(page.Locator(".az-preview .az-ann-thumb img")).ToBeVisibleAsync();

            await page.GetByRole(AriaRole.Button, new() { Name = "Dərc et" }).ClickAsync();
            // Kanonik ünvan slug-lıdır (V7 qaydası): /announcements/e2e-acar-desti-tapilib.
            await page.WaitForURLAsync(new Regex(@"/announcements/[a-z0-9-]+\?created=1$"));
            var slug = Regex.Match(page.Url, @"/announcements/([a-z0-9-]+)").Groups[1].Value;

            await Expect(page.Locator(".az-article-figure img")).ToBeVisibleAsync();
            await Expect(page.Locator(".az-article")).ToContainTextAsync("tarixinədək");

            // Şəkil ünvanı elanın id-si ilədir (slug yalnız səhifənin ünvanıdır).
            var imageSrc = await page.Locator(".az-article-figure img").GetAttributeAsync("src") ?? string.Empty;
            var id = int.Parse(Regex.Match(imageSrc, @"/media/announcements/(\d+)").Groups[1].Value);

            // WhatsApp/Telegram JavaScript işlətmir: önizləmə teqləri serverdən gələn HTML-də olmalıdır.
            var anonymous = await Fixture.Browser.NewContextAsync(new() { BaseURL = AppFixture.BaseUrl });
            var html = await (await anonymous.APIRequest.GetAsync($"/announcements/{slug}")).TextAsync();
            Assert.Contains($"<meta property=\"og:title\" content=\"{title}\"", html);
            Assert.Contains("<meta property=\"og:type\" content=\"article\"", html);
            var ogImage = Regex.Match(html, "<meta property=\"og:image\" content=\"([^\"]+)\"").Groups[1].Value;
            Assert.Matches($@"^http://127\.0\.0\.1:5397/media/announcements/{id}\?v=[0-9a-f]+$", ogImage);

            var image = await anonymous.APIRequest.GetAsync(ogImage);
            Assert.Equal(200, image.Status);
            Assert.StartsWith("image/", image.Headers["content-type"]);
            await anonymous.CloseAsync();

            Assert.Empty(errors);
        }
        finally
        {
            File.Delete(imagePath);
        }
    }

    [Fact]
    public async Task Visitor_SendsContactMessage_AdminSeesItAndMarksItHandled()
    {
        var page = await Fixture.NewPageAsync();
        var errors = CollectErrors(page);
        await page.GotoAsync("/contact");

        var subject = $"E2E: cümə günü 3-cü para səhv göstərilir {Random.Shared.Next(1000, 9999)}";
        await page.Locator("label.az-chip-radio", new() { HasText = "Cədvəldə səhv" }).ClickAsync();
        await page.Locator("input[name='name']").FillAsync("Sınaq Ziyarətçi");
        await page.Locator("input[name='email']").FillAsync("ziyaretci@e2e.azmiu");
        await page.Locator("input[name='subject']").FillAsync(subject);
        await page.Locator("textarea[name='message']").FillAsync("MM-26-1 qrupunun cədvəlində cümə günü üçüncü para iki dəfə yazılıb.");

        // Forma açılandan göndərilənə qədər ən azı 3 saniyə keçməlidir (bot qoruması).
        await page.WaitForTimeoutAsync(3500);
        await page.Locator("form[action='/contact/send'] button[type='submit']").ClickAsync();
        await Expect(page.Locator(".az-contact-done h2")).ToHaveTextAsync("Müraciətiniz göndərildi");

        var admin = await Fixture.NewPageAsync();
        admin.Dialog += (_, dialog) => _ = dialog.AcceptAsync();
        await LoginAsync(admin, AppFixture.AdminEmail, AppFixture.AdminPassword, "/admin?tab=contact");
        await Expect(admin.Locator(".az-admin-nav-item[aria-current='page'] .az-admin-badge")).ToBeVisibleAsync();

        var item = admin.Locator("article.az-report-item", new() { HasText = subject });
        await Expect(item).ToContainTextAsync("Cədvəldə səhv");
        await Expect(item.Locator("a[href^='mailto:ziyaretci@e2e.azmiu']").First).ToBeVisibleAsync();

        await item.GetByRole(AriaRole.Button, new() { Name = "Baxıldı" }).ClickAsync();
        await Expect(admin.Locator(".az-alert.ok")).ToContainTextAsync("Müraciət baxılmış kimi qeyd olundu.");
        await Expect(item).ToHaveCountAsync(0);

        Assert.Empty(errors);
    }

    [Fact]
    public async Task Admin_CannotPutTwoGroupsInTheSameRoomAtTheSameTime()
    {
        using var api = await AdminApiAsync();
        var first = await CreateGroupAsync(api);
        var second = await CreateGroupAsync(api);
        var room = $"E2E korpus, {Random.Shared.Next(100, 999)}";

        using (var lesson = await api.PostAsJsonAsync("api/schedule/lessons", new
        {
            groupId = first.Id, dayOfWeek = 1, pairNumber = 1, startTime = "08:30:00", endTime = "09:50:00",
            subject = "E2E Fizika", room, lessonType = 0, weekType = 0
        }))
        {
            lesson.EnsureSuccessStatusCode();
        }

        var page = await Fixture.NewPageAsync();
        var errors = CollectErrors(page);
        await LoginAsync(page, AppFixture.AdminEmail, AppFixture.AdminPassword, "/admin?tab=schedule");
        await page.Locator(".az-admin-head-tools select").SelectOptionAsync(second.Id.ToString());
        await page.GetByRole(AriaRole.Button, new() { Name = "Dərs əlavə et" }).ClickAsync();

        var form = page.Locator("form.az-lesson-form");
        await form.Locator("label.az-field", new() { HasText = "Fənn" }).Locator("input").FillAsync("E2E Tarix");
        await form.Locator("label.az-field", new() { HasText = "Otaq" }).Locator("input").FillAsync(room.ToUpperInvariant());
        await form.GetByRole(AriaRole.Button, new() { Name = "Yadda saxla" }).ClickAsync();

        // Otaq adı böyük/kiçik hərflə fərqli yazılsa da eyni otaqdır.
        await Expect(page.Locator(".az-admin-main > .az-alert[role='alert']")).ToContainTextAsync("otağı bu vaxt məşğuldur");
        await Expect(page.Locator(".az-admin-main > .az-alert[role='alert']")).ToContainTextAsync(first.Code);

        Assert.Empty(errors);
    }

    [Fact]
    public async Task PublicPages_ShowUniversityContacts_PreviewTags_Manifest_AndLocalIcons()
    {
        var page = await Fixture.NewPageAsync();
        var errors = CollectErrors(page);

        foreach (var (path, heading) in new[] { ("/privacy", "Məxfilik siyasəti"), ("/faq", "Tez-tez verilən suallar"), ("/contact", "Bizə yazın") })
        {
            var response = await page.GotoAsync(path);
            Assert.Equal(200, response!.Status);
            await Expect(page.Locator("main h1")).ToContainTextAsync(heading);
        }

        // Əlaqə səhifəsindəki sosial ikonlar siyahı nöqtəsiz; FAQ linki sualı açıq göstərir.
        Assert.Equal("none", await page.Locator(".az-contact-social").EvaluateAsync<string>("e => getComputedStyle(e).listStyleType"));
        await page.Locator(".az-contact-links a[href='/faq#teqvim']").ClickAsync();
        await Expect(page.Locator("details#teqvim")).ToHaveAttributeAsync("open", "");

        var footer = page.Locator("footer.az-footer");
        await Expect(footer.Locator("a[href='tel:+994125391045']")).ToHaveTextAsync("(+994 12) 539 10 45");
        await Expect(footer.Locator("a[href='mailto:info@azmiu.edu.az']")).ToBeVisibleAsync();
        await Expect(footer.Locator("a[href='/privacy']").First).ToBeVisibleAsync();

        // İkonlar saytın özündən gəlir (xarici sorğular testdə bloklanır) və kiçik subset şriftindəndir: 150 KB-lıq tam
        // solid şrift (unicode-range-siz ehtiyat) saytın öz ikonları üçün yüklənmir.
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        var solid = await page.EvaluateAsync<string[]>(
            "() => [...document.fonts].filter(f => f.family.includes('Font Awesome 6 Free') && f.weight === '900')" +
            ".map(f => (f.unicodeRange === 'U+0-10FFFF' ? 'full:' : 'subset:') + f.status)");
        Assert.Contains("subset:loaded", solid);
        Assert.Contains("full:unloaded", solid);
        Assert.True(await page.Locator("footer .fa-phone").EvaluateAsync<double>("e => e.getBoundingClientRect().width") > 0);

        var html = await (await page.APIRequest.GetAsync("/")).TextAsync();
        Assert.Single(MetaDescription().Matches(html));
        Assert.Contains("<meta property=\"og:image\" content=\"http://127.0.0.1:5397/icons/og-image.jpg\"", html);
        Assert.Contains("<link rel=\"manifest\" href=\"manifest.webmanifest\"", html);

        using var manifest = JsonDocument.Parse(await (await page.APIRequest.GetAsync("/manifest.webmanifest")).TextAsync());
        Assert.Equal("AZMİU", manifest.RootElement.GetProperty("short_name").GetString());
        foreach (var icon in manifest.RootElement.GetProperty("icons").EnumerateArray())
            Assert.Equal(200, (await page.APIRequest.GetAsync(icon.GetProperty("src").GetString()!)).Status);

        Assert.Empty(errors);
    }

    /// <summary>InputFile dinləyicisi interop qurulandan sonra bağlanır — önizləmə görünənə qədər fayl təkrar qoyulur.</summary>
    private static async Task SelectImageAsync(IPage page, string path)
    {
        var input = page.Locator(".az-image-drop input[type='file']");
        var preview = page.Locator(".az-image-pick img");

        for (var attempt = 0; attempt < 5; attempt++)
        {
            await input.SetInputFilesAsync(path);
            try
            {
                await Expect(preview).ToBeVisibleAsync(new() { Timeout = 3000 });
                return;
            }
            catch (PlaywrightException)
            {
                await input.SetInputFilesAsync(Array.Empty<string>());
            }
        }

        Assert.Fail("Şəkil seçilmədi.");
    }

    private async Task<int> BusiestGroupAsync()
    {
        using var api = Fixture.CreateApiClient();
        var faculties = await api.GetFromJsonAsync<List<FacultyItem>>("api/academic/faculties");
        return faculties!.SelectMany(f => f.Groups).OrderByDescending(g => g.LessonCount).First().Id;
    }

    private async Task<HttpClient> AdminApiAsync()
    {
        var api = Fixture.CreateApiClient();
        using var login = await api.PostAsJsonAsync("api/auth/login", new { email = AppFixture.AdminEmail, password = AppFixture.AdminPassword });
        login.EnsureSuccessStatusCode();
        var token = (await login.Content.ReadFromJsonAsync<TokenItem>())!.AccessToken;
        api.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return api;
    }

    /// <summary>Elanlar səhifəsi «Hamısı» ilə açılır: universitet və tələbə elanları bir lentdədir.</summary>
    [Fact]
    public async Task Announcements_AllTab_ShowsUniversityAndStudentTogether()
    {
        var page = await Fixture.NewPageAsync();
        var errors = CollectErrors(page);
        await page.GotoAsync("/announcements");

        var tabs = page.Locator(".az-list-tools .az-tab");
        await Expect(tabs.First).ToContainTextAsync("Hamısı");
        await Expect(tabs.First).ToHaveAttributeAsync("aria-selected", "true");

        await Expect(page.Locator(".az-feed .az-ann.is-official").First).ToBeVisibleAsync();
        await Expect(page.Locator(".az-feed .az-ann.is-student").First).ToBeVisibleAsync();

        // «Universitet» bölməsi yalnız rəsmi və müəllim elanlarını göstərir.
        await tabs.Filter(new() { HasText = "Universitet" }).ClickAsync();
        await Expect(page.Locator(".az-feed .az-ann.is-official").First).ToBeVisibleAsync();
        await Expect(page.Locator(".az-feed .az-ann.is-student")).ToHaveCountAsync(0);

        // Geri qayıdanda yenə hamısı görünür.
        await tabs.First.ClickAsync();
        await Expect(page.Locator(".az-feed .az-ann.is-student").First).ToBeVisibleAsync();

        Assert.Empty(errors);
    }

    private static async Task<(int Id, string Code)> CreateGroupAsync(HttpClient api)
    {
        var faculties = await api.GetFromJsonAsync<List<FacultyItem>>("api/academic/faculties");
        var code = "OTQ-" + Random.Shared.Next(1000, 9999);
        using var created = await api.PostAsJsonAsync("api/academic/groups", new { code, course = 1, facultyId = faculties![0].Id });
        created.EnsureSuccessStatusCode();
        return ((await created.Content.ReadFromJsonAsync<GroupItem>())!.Id, code);
    }

    [GeneratedRegex("<meta name=\"description\"")]
    private static partial Regex MetaDescription();

    private sealed record TokenItem(string AccessToken);

    private sealed record FacultyItem(int Id, List<GroupItem> Groups);

    private sealed record GroupItem(int Id, int LessonCount = 0);
}
