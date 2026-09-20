using System.Net;
using System.Net.Http.Json;
using Azmiu.Shared.Dtos.Announcements;
using Azmiu.Shared.Enums;
using Azmiu.Shared.Seo;
using Microsoft.EntityFrameworkCore;

namespace Azmiu.Tests;

/// <summary>
/// Kanonik (slug-lı) ünvanlar — V7-dəki qayda: slug başlıqdan düzəlir, unikaldır, başlıq dəyişəndə sabit qalır,
/// köhnə id-li ünvan isə işləməyə davam edir.
/// </summary>
public class SlugUrlTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory;

    public SlugUrlTests(ApiFactory factory) => _factory = factory;

    private async Task<HttpClient> AdminAsync()
    {
        var auth = await _factory.LoginAsync(_factory.CreateClient(), ApiFactory.AdminEmail, ApiFactory.AdminPassword);
        return _factory.CreateClient(auth.AccessToken);
    }

    private static CreateAnnouncementRequest Announcement(string title) => new()
    {
        Title = title,
        Body = "Slug ünvanlarının yoxlanması üçün elan mətni.",
        Category = AnnouncementCategory.General,
        Official = true
    };

    [Theory]
    // ToLowerInvariant «İ» və «Ə» hərflərini itirir — transliterasiya açıq şəkildə edilir.
    [InlineData("İT-26-1", "it-26-1")]
    [InlineData("Payız semestrinin dərs cədvəli", "payiz-semestrinin-ders-cedveli")]
    [InlineData("Şəhər, Çıraq və Ğəribə   ad", "seher-ciraq-ve-geribe-ad")]
    [InlineData("   ", "elan")]
    // Tam rəqəmli slug köhnə id-li ünvanla qarışmasın.
    [InlineData("2026", "2026-elan")]
    public void Slugger_TransliteratesAzerbaijaniLetters(string title, string expected) =>
        Assert.Equal(expected, Slugger.From(title));

    [Theory]
    [InlineData("it-26-1", true)]
    [InlineData("Bad Slug", false)]
    [InlineData("../etc/passwd", false)]
    [InlineData("it_26", false)]
    [InlineData("", false)]
    public void Slugger_WellFormedRejectsEverythingButLowercaseAndDashes(string slug, bool expected) =>
        Assert.Equal(expected, Slugger.IsWellFormed(slug));

    [Fact]
    public async Task Announcement_GetsUniqueSlug_KeepsItAfterRename_AndOpensBothWays()
    {
        using var admin = await AdminAsync();
        var title = "Payız semestrinin cədvəli " + Guid.NewGuid().ToString("N")[..5];

        AnnouncementDto created;
        using (var response = await admin.PostAsJsonAsync("/api/announcements", Announcement(title)))
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            created = (await response.Content.ReadFromJsonAsync<AnnouncementDto>())!;
        }

        Assert.Equal(Slugger.From(title), created.Slug);

        // Eyni başlıqlı ikinci elan: slug unikal qalır.
        AnnouncementDto second;
        using (var response = await admin.PostAsJsonAsync("/api/announcements", Announcement(title)))
            second = (await response.Content.ReadFromJsonAsync<AnnouncementDto>())!;
        Assert.Equal(created.Slug + "-2", second.Slug);

        // Kanonik ünvan və köhnə id-li ünvan eyni elanı açır (hər ikisi public).
        using var anonymous = _factory.CreateClient();
        var bySlug = await anonymous.GetFromJsonAsync<AnnouncementDto>($"/api/announcements/slug/{created.Slug}");
        Assert.Equal(created.Id, bySlug!.Id);
        var byId = await anonymous.GetFromJsonAsync<AnnouncementDto>($"/api/announcements/{created.Id}");
        Assert.Equal(created.Slug, byId!.Slug);

        // Başlıq dəyişir, slug qalır — paylaşılmış link qırılmır.
        var renamed = Announcement("Tamam başqa başlıq " + Guid.NewGuid().ToString("N")[..5]);
        using (var response = await admin.PutAsJsonAsync($"/api/announcements/{created.Id}", renamed))
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal(created.Slug, (await response.Content.ReadFromJsonAsync<AnnouncementDto>())!.Slug);
        }
    }

    [Fact]
    public async Task UnknownOrMalformedSlug_Returns404()
    {
        using var anonymous = _factory.CreateClient();

        using (var missing = await anonymous.GetAsync("/api/announcements/slug/belə-elan-yoxdur"))
            Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);

        // Slug yalnız kiçik hərf, rəqəm və tiredir — başqa şey bazaya belə getmir.
        using (var malformed = await anonymous.GetAsync("/api/announcements/slug/..%2Fadmin"))
            Assert.Equal(HttpStatusCode.NotFound, malformed.StatusCode);
    }

    [Fact]
    public async Task OldAnnouncementWithoutSlug_GetsOneOnEdit()
    {
        using var admin = await AdminAsync();
        var title = "Slugsuz köhnə elan " + Guid.NewGuid().ToString("N")[..5];

        AnnouncementDto created;
        using (var response = await admin.PostAsJsonAsync("/api/announcements", Announcement(title)))
            created = (await response.Content.ReadFromJsonAsync<AnnouncementDto>())!;

        // Slug sütunu əlavə olunmazdan əvvəlki sətirlərin vəziyyəti.
        await _factory.WithDbAsync(async db =>
        {
            var row = await db.Announcements.FirstAsync(a => a.Id == created.Id);
            row.Slug = null;
            await db.SaveChangesAsync();
        });

        using (var response = await admin.PutAsJsonAsync($"/api/announcements/{created.Id}", Announcement(title)))
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.True(Slugger.IsWellFormed((await response.Content.ReadFromJsonAsync<AnnouncementDto>())!.Slug));
        }
    }
}
