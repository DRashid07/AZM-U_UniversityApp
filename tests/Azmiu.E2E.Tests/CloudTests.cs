using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Azmiu.E2E.Tests;

[Collection("e2e")]
public class CloudTests : E2ETestBase
{
    public CloudTests(AppFixture fixture) : base(fixture) { }

    private static string WritePdf(string name)
    {
        var path = Path.Combine(Path.GetTempPath(), $"azmiu-e2e-{Guid.NewGuid():N}-{name}");
        File.WriteAllBytes(path, Encoding.UTF8.GetBytes("%PDF-1.7\n% AZMİU E2E\n"));
        return path;
    }

    /// <summary>
    /// Blazor-un InputFile-ı «change» dinləyicisini JS interop qurulandan sonra bağlayır; test isə faylı
    /// dərhal qoyur və hadisə itə bilər (istifadəçidə belə olmur — o, dialoqu açana qədər interop hazırdır).
    /// Ona görə fayl seçildiyi görünənə qədər təkrar qoyulur.
    /// </summary>
    private static async Task SetFileAsync(ILocator scope, string path)
    {
        var input = scope.Locator("input[type='file']");
        var selectedName = scope.Locator(".az-field-foot.az-muted");

        for (var attempt = 0; attempt < 5; attempt++)
        {
            await input.SetInputFilesAsync(path);
            try
            {
                await Expect(selectedName).ToBeVisibleAsync(new() { Timeout = 3000 });
                return;
            }
            catch (PlaywrightException)
            {
                await input.SetInputFilesAsync(Array.Empty<string>());
            }
        }

        Assert.Fail($"Fayl seçilmədi: {path}");
    }

    /// <summary>
    /// Buludun tam dövrəsi: müəllim material yükləyir və tapşırıq verir, tələbə isə materialı görüb
    /// öz sərbəst işini göndərir, müəllim onu qiymətləndirir.
    /// </summary>
    [Fact]
    public async Task Teacher_PublishesMaterialAndAssignment_StudentSubmits_TeacherReviews()
    {
        var teacherPage = await Fixture.NewPageAsync();
        teacherPage.Dialog += (_, dialog) => _ = dialog.AcceptAsync();
        await LoginAsync(teacherPage, AppFixture.TeacherEmail, AppFixture.TeacherPassword, "/cloud");

        // Demo seed müəllim üçün bir fənn yaradır.
        await Expect(teacherPage.Locator("h1")).ToHaveTextAsync("Tikinti materialları");

        var materialPath = WritePdf("muhazire.pdf");
        await teacherPage.Locator("input[placeholder^='məs. 3-cü mühazirə']").FillAsync("E2E mühazirə");
        await SetFileAsync(teacherPage.Locator(".az-cloud-upload"), materialPath);
        await teacherPage.GetByRole(AriaRole.Button, new() { Name = "Yüklə" }).ClickAsync();
        await Expect(teacherPage.Locator(".az-file-row", new() { HasText = "E2E mühazirə" })).ToBeVisibleAsync();

        var title = "E2E sərbəst iş " + Guid.NewGuid().ToString("N")[..4];
        await teacherPage.Locator("input[placeholder^='məs. Sərbəst iş 1']").FillAsync(title);
        await teacherPage.Locator("input[type='datetime-local']").FillAsync(DateTime.Now.AddDays(10).ToString("yyyy-MM-ddTHH:mm"));
        await teacherPage.GetByRole(AriaRole.Button, new() { Name = "Tapşırıq ver" }).ClickAsync();
        await Expect(teacherPage.Locator(".az-assignment", new() { HasText = title })).ToBeVisibleAsync();

        // --- Tələbə ---
        var studentPage = await Fixture.NewPageAsync();
        await LoginAsync(studentPage, AppFixture.StudentEmail, AppFixture.StudentPassword, "/cloud");

        await Expect(studentPage.Locator(".az-file-row", new() { HasText = "E2E mühazirə" })).ToBeVisibleAsync();

        var assignmentCard = studentPage.Locator(".az-assignment", new() { HasText = title });
        await SetFileAsync(assignmentCard, WritePdf("serbest-is.pdf"));
        await assignmentCard.GetByRole(AriaRole.Button, new() { Name = "Göndər" }).ClickAsync();
        await Expect(assignmentCard.Locator(".az-file-row", new() { HasText = "Göndərdiyiniz iş" })).ToBeVisibleAsync();

        // --- Müəllim işi yoxlayır ---
        await teacherPage.ReloadAsync();
        var teacherCard = teacherPage.Locator(".az-assignment", new() { HasText = title });
        await teacherCard.GetByRole(AriaRole.Button, new() { Name = "Gələn işlər" }).ClickAsync();
        await Expect(teacherCard.Locator(".az-submission")).ToBeVisibleAsync();

        await teacherCard.GetByRole(AriaRole.Button, new() { Name = "Qiymətləndir" }).ClickAsync();
        await teacherCard.Locator("input[type='number']").FillAsync("9");
        await teacherCard.Locator("textarea[placeholder='Tələbəyə qısa rəy']").FillAsync("E2E rəyi");
        await teacherCard.GetByRole(AriaRole.Button, new() { Name = "Yadda saxla" }).ClickAsync();
        await Expect(teacherCard.Locator(".az-pill", new() { HasText = "9 bal" })).ToBeVisibleAsync();

        // Tələbə balı və rəyi görür.
        await studentPage.ReloadAsync();
        var reviewed = studentPage.Locator(".az-assignment", new() { HasText = title });
        await Expect(reviewed.Locator(".az-alert.ok")).ToContainTextAsync("9 bal");
        await Expect(reviewed.Locator(".az-alert.ok")).ToContainTextAsync("E2E rəyi");
    }

    /// <summary>Bulud yalnız daxil olmuş istifadəçi üçündür və robotlara bağlıdır.</summary>
    [Fact]
    public async Task Cloud_RequiresLogin_AndIsDisallowedForRobots()
    {
        var page = await Fixture.NewPageAsync();
        await page.GotoAsync("/cloud");
        await Expect(page).ToHaveURLAsync(new Regex(@"/login"));

        var robots = await page.APIRequest.GetAsync($"{AppFixture.BaseUrl}/robots.txt");
        Assert.Contains("Disallow: /", await robots.TextAsync());
    }
}
