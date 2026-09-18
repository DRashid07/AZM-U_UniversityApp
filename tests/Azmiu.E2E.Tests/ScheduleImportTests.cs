using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Azmiu.E2E.Tests;

/// <summary>
/// Admin cədvəli fayldan yükləyir: xətalı fayl sətir nömrəsi ilə rədd olunur, düzəldilmiş fayl əvvəlcə
/// yoxlanır, sonra tətbiq edilir.
/// </summary>
[Collection("e2e")]
public class ScheduleImportTests : E2ETestBase
{
    public ScheduleImportTests(AppFixture fixture) : base(fixture) { }

    [Fact]
    public async Task Admin_ImportsCsv_BrokenRowIsReported_FixedFileIsCheckedThenApplied()
    {
        var (groupId, code) = await CreateGroupAsync();

        var broken = WriteCsv("sehv.csv", $"""
            Qrup;Gün;Para;Fənn;Növ;Həftə
            {code};Bazar ertəsi;1;E2E Fizika;Mühazirə;Hər həftə
            {code};Bazar günü;3;E2E Tarix;Məşğələ;Üst
            """);
        var fixedFile = WriteCsv("duz.csv", $"""
            Qrup;Gün;Para;Fənn;Növ;Həftə
            {code};Bazar ertəsi;1;E2E Fizika;Mühazirə;Hər həftə
            {code};Çərşənbə;2;E2E Tarix;Məşğələ;Üst
            """);

        try
        {
            var page = await Fixture.NewPageAsync();
            var errors = CollectErrors(page);
            await LoginAsync(page, AppFixture.AdminEmail, AppFixture.AdminPassword, "/admin?tab=schedule");

            var panel = page.Locator(".az-transfer");
            await panel.Locator(".az-card-h button").ClickAsync();
            var check = panel.GetByRole(AriaRole.Button, new() { Name = "Yoxla" });
            var apply = panel.GetByRole(AriaRole.Button, new() { Name = "Tətbiq et" });

            await SetFileAsync(panel, broken);
            await check.ClickAsync();
            await Expect(panel.Locator(".az-alert[role='alert']")).ToContainTextAsync("sətirdə xəta var");
            await Expect(panel.Locator(".az-import-errors tbody tr")).ToHaveCountAsync(1);
            await Expect(panel.Locator(".az-import-errors tbody tr td").First).ToHaveTextAsync("3");
            await Expect(apply).ToBeDisabledAsync();

            await SetFileAsync(panel, fixedFile);
            await check.ClickAsync();
            await Expect(panel.Locator(".az-alert.ok")).ToContainTextAsync("Xəta yoxdur");
            await Expect(panel.Locator(".az-import-summary")).ToContainTextAsync("2 dərs yaradılacaq");

            await apply.ClickAsync();
            await Expect(panel.Locator(".az-alert.ok")).ToContainTextAsync("Cədvəl yükləndi: 2 dərs.");

            using var api = Fixture.CreateApiClient();
            var schedule = await api.GetStringAsync($"api/schedule/groups/{groupId}");
            Assert.Contains("E2E Fizika", schedule);
            Assert.Contains("E2E Tarix", schedule);

            Assert.Empty(errors);
        }
        finally
        {
            File.Delete(broken);
            File.Delete(fixedFile);
        }
    }

    /// <summary>
    /// InputFile «change» dinləyicisini interop qurulandan sonra bağlayır — fayl adı görünənə qədər təkrar qoyulur
    /// (CloudTests-dəki kimi; burada ad da yoxlanır, çünki ikinci fayl birincinin yerinə seçilir).
    /// </summary>
    private static async Task SetFileAsync(ILocator scope, string path)
    {
        var input = scope.Locator("input[type='file']");
        var selected = scope.Locator(".az-field-foot.az-muted", new() { HasText = Path.GetFileName(path) });

        for (var attempt = 0; attempt < 5; attempt++)
        {
            await input.SetInputFilesAsync(path);
            try
            {
                await Expect(selected).ToBeVisibleAsync(new() { Timeout = 3000 });
                return;
            }
            catch (PlaywrightException)
            {
                await input.SetInputFilesAsync(Array.Empty<string>());
            }
        }

        Assert.Fail($"Fayl seçilmədi: {path}");
    }

    private static string WriteCsv(string name, string text)
    {
        var path = Path.Combine(Path.GetTempPath(), $"azmiu-e2e-{Guid.NewGuid():N}-{name}");
        File.WriteAllText(path, text.Replace("\n", "\r\n"), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
        return path;
    }

    private async Task<(int Id, string Code)> CreateGroupAsync()
    {
        using var api = Fixture.CreateApiClient();
        using var login = await api.PostAsJsonAsync("api/auth/login", new { email = AppFixture.AdminEmail, password = AppFixture.AdminPassword });
        login.EnsureSuccessStatusCode();
        var token = (await login.Content.ReadFromJsonAsync<TokenItem>())!.AccessToken;
        api.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var faculties = await api.GetFromJsonAsync<List<FacultyItem>>("api/academic/faculties");
        var code = "IMP-" + Random.Shared.Next(1000, 9999);
        using var created = await api.PostAsJsonAsync("api/academic/groups", new { code, course = 1, facultyId = faculties![0].Id });
        created.EnsureSuccessStatusCode();
        return ((await created.Content.ReadFromJsonAsync<GroupItem>())!.Id, code);
    }

    private sealed record TokenItem(string AccessToken);

    private sealed record FacultyItem(int Id);

    private sealed record GroupItem(int Id);
}
