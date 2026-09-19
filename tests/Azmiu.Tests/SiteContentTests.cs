using System.Net;
using System.Net.Http.Json;
using Azmiu.Api.SiteContent;
using Azmiu.Shared.Dtos.Admin;
using Azmiu.Shared.Dtos.SiteContent;
using Azmiu.Shared.Enums;
using Microsoft.EntityFrameworkCore;

namespace Azmiu.Tests;

/// <summary>
/// Ana səhifənin məzmunu (V7 SiteContent kimi): hamı oxuyur, yalnız admin dəyişir; dəyişiklik keşdən keçib dərhal görünür,
/// gizlədilən element qonağa çatmır, ilkin məzmun bir dəfə yazılır və uydurma rəy yoxdur.
/// </summary>
public class SiteContentTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory;

    public SiteContentTests(ApiFactory factory) => _factory = factory;

    private async Task<HttpClient> AdminAsync()
    {
        var auth = await _factory.LoginAsync(_factory.CreateClient(), ApiFactory.AdminEmail, ApiFactory.AdminPassword);
        return _factory.CreateClient(auth.AccessToken);
    }

    private async Task<HomeContentDto> HomeAsync()
    {
        using var anonymous = _factory.CreateClient();
        return (await anonymous.GetFromJsonAsync<HomeContentDto>("/api/site-content/home"))!;
    }

    private static ServiceCardDto Card(string title, string link = "/schedule", string icon = "fa-solid fa-star") => new()
    {
        Label = "Test",
        Title = title,
        Text = "Test kartının mətni.",
        Points = "Birinci\n\n  İkinci  \nÜçüncü\nDördüncü",
        ButtonLabel = "Bax",
        LinkUrl = link,
        Icon = icon,
        Tone = SiteTone.Green,
        Visual = ServiceVisual.Notifications,
        SortOrder = 900
    };

    [Fact]
    public async Task Home_IsPublic_WithSeededContent_RealStats_AndNoInventedTestimonials()
    {
        var home = await HomeAsync();

        Assert.Equal(SiteTextsDefaults.Create().HeroEyebrow, home.Texts.HeroEyebrow);
        foreach (var seeded in SiteContentDefaults.Services())
            Assert.Contains(home.Services, s => s.Title == seeded.Title);
        Assert.Contains(home.Services, s => s.Label == "Bildirişlər" && s.Visual == ServiceVisual.Notifications);
        Assert.NotEmpty(home.About);
        Assert.NotEmpty(home.Faq);

        // Rəylər əvvəlcədən yazılmır — yalnız bu testlərin əlavə etdikləri ola bilər.
        Assert.All(home.Testimonials, t => Assert.StartsWith("Test", t.AuthorName));

        // Rəqəmlər bazadan: yeddi real fakültə.
        Assert.Equal(7, home.Stats.Faculties);
        Assert.True(home.Stats.Groups > 0);
    }

    [Fact]
    public async Task Changes_RequireAdmin()
    {
        using var anonymous = _factory.CreateClient();
        using (var response = await anonymous.PutAsJsonAsync("/api/site-content/texts", SiteTextsDefaults.Create()))
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        using (var response = await anonymous.GetAsync("/api/site-content"))
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);

        var student = await _factory.LoginAsync(_factory.CreateClient(), await _factory.CreateStudentAsync());
        using var studentClient = _factory.CreateClient(student.AccessToken);
        using (var response = await studentClient.PostAsJsonAsync("/api/site-content/faq", new FaqItemDto { Question = "S?", Answer = "C." }))
            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task TextChange_IsVisibleAtOnce_ThroughTheCache_AndAudited()
    {
        // Birinci sorğu cavabı keşə qoyur.
        Assert.Equal(SiteTextsDefaults.Create().CtaTitle, (await HomeAsync()).Texts.CtaTitle);

        using var admin = await AdminAsync();
        var texts = (await admin.GetFromJsonAsync<SiteContentAdminDto>("/api/site-content"))!.Texts;
        texts.CtaTitle = "Test çağırışı " + Guid.NewGuid().ToString("N")[..6];
        using (var saved = await admin.PutAsJsonAsync("/api/site-content/texts", texts))
            Assert.Equal(HttpStatusCode.OK, saved.StatusCode);

        Assert.Equal(texts.CtaTitle, (await HomeAsync()).Texts.CtaTitle);

        await _factory.WithDbAsync(async db =>
        {
            Assert.True(await db.AuditLogs.AnyAsync(a => a.Action == AuditActions.SiteContentUpdated && a.Details!.Contains("CtaTitle")));
            // Semestr ayarları ilə eyni cədvəldədir — açarlar «Home:» ilə başlayır.
            Assert.True(await db.SiteSettings.AnyAsync(s => s.Key == SiteContentService.KeyPrefix + "CtaTitle"));
        });

        // Məcburi başlıq boş göndərilə bilməz.
        texts.HeroTitle = "";
        using (var invalid = await admin.PutAsJsonAsync("/api/site-content/texts", texts))
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
    }

    [Fact]
    public async Task ServiceCard_ValidatesLinkAndIcon_HidesAndDeletes()
    {
        using var admin = await AdminAsync();

        using (var badLink = await admin.PostAsJsonAsync("/api/site-content/services", Card("Pis link", link: "javascript:alert(1)")))
            Assert.Equal(HttpStatusCode.BadRequest, badLink.StatusCode);
        using (var protocolRelative = await admin.PostAsJsonAsync("/api/site-content/services", Card("Pis link", link: "//evil.example")))
            Assert.Equal(HttpStatusCode.BadRequest, protocolRelative.StatusCode);
        using (var badIcon = await admin.PostAsJsonAsync("/api/site-content/services", Card("Pis ikon", icon: "fa-solid fa-x\" onclick=\"x")))
            Assert.Equal(HttpStatusCode.BadRequest, badIcon.StatusCode);

        var title = "Test xidməti " + Guid.NewGuid().ToString("N")[..6];
        ServiceCardDto created;
        using (var response = await admin.PostAsJsonAsync("/api/site-content/services", Card(title)))
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            created = (await response.Content.ReadFromJsonAsync<ServiceCardDto>())!;
        }

        // Nişanlar təmizlənir: boş sətir atılır, ən çox üçü qalır.
        Assert.Equal("Birinci\nİkinci\nÜçüncü", created.Points);
        var home = await HomeAsync();
        Assert.Equal(title, home.Services.Last().Title);

        created.IsActive = false;
        using (var hidden = await admin.PutAsJsonAsync($"/api/site-content/services/{created.Id}", created))
            Assert.Equal(HttpStatusCode.OK, hidden.StatusCode);
        Assert.DoesNotContain((await HomeAsync()).Services, s => s.Id == created.Id);
        Assert.Contains((await admin.GetFromJsonAsync<SiteContentAdminDto>("/api/site-content"))!.Services, s => s.Id == created.Id && !s.IsActive);

        using (var deleted = await admin.DeleteAsync($"/api/site-content/services/{created.Id}"))
            Assert.Equal(HttpStatusCode.OK, deleted.StatusCode);
        using (var gone = await admin.DeleteAsync($"/api/site-content/services/{created.Id}"))
            Assert.Equal(HttpStatusCode.NotFound, gone.StatusCode);
        using (var missing = await admin.PutAsJsonAsync($"/api/site-content/services/{created.Id}", created))
            Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);

        await _factory.WithDbAsync(async db =>
            Assert.True(await db.AuditLogs.AnyAsync(a => a.Action == AuditActions.SiteContentDeleted && a.Details!.Contains(title))));
    }

    [Fact]
    public async Task Testimonial_AndFaq_AppearOnHome_InOrder()
    {
        using var admin = await AdminAsync();
        var author = "Test Tələbə " + Guid.NewGuid().ToString("N")[..6];

        TestimonialDto testimonial;
        using (var response = await admin.PostAsJsonAsync("/api/site-content/testimonials",
                   new TestimonialDto { AuthorName = author, Role = "İT-26-1 qrupunun tələbəsi", Text = "Cədvəl telefonumda özü yenilənir." }))
            testimonial = (await response.Content.ReadFromJsonAsync<TestimonialDto>())!;

        var question = "Test sualı " + Guid.NewGuid().ToString("N")[..6];
        using (var response = await admin.PostAsJsonAsync("/api/site-content/faq", new FaqItemDto { Question = question, Answer = "Test cavabı.", SortOrder = 0 }))
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var home = await HomeAsync();
        Assert.Contains(home.Testimonials, t => t.AuthorName == author);
        Assert.Equal(question, home.Faq.First().Question);

        using (var deleted = await admin.DeleteAsync($"/api/site-content/testimonials/{testimonial.Id}"))
            Assert.Equal(HttpStatusCode.OK, deleted.StatusCode);
        Assert.DoesNotContain((await HomeAsync()).Testimonials, t => t.AuthorName == author);
    }

    [Fact]
    public async Task Defaults_AreSeededOnce_DeletedBlocksDoNotComeBack()
    {
        await _factory.WithDbAsync(async db =>
        {
            var blocks = await db.AboutBlocks.ToListAsync();
            db.AboutBlocks.RemoveRange(blocks);
            await db.SaveChangesAsync();

            // Növbəti deploy-da (migrate işi) doldurma yenidən işləyir — admin sildiyi geri gəlməməlidir.
            await SiteContentDefaults.SeedAsync(db);
            Assert.Equal(0, await db.AboutBlocks.CountAsync());

            db.AboutBlocks.AddRange(SiteContentDefaults.About());
            await db.SaveChangesAsync();
        });
    }
}
