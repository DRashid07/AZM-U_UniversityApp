extern alias webapp;

using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Azmiu.Tests;

/// <summary>
/// Açıq səhifələr (məxfilik, FAQ, əlaqə), link önizləməsinin teqləri, PWA faylları və CDN-siz ikonlar.
/// API qəsdən əlçatmazdır — səhifələr yenə açılmalıdır.
/// </summary>
public partial class PublicPagesTests : IClassFixture<WebFactory>, IClassFixture<IndexableWebFactory>
{
    private readonly WebFactory _factory;
    private readonly IndexableWebFactory _indexable;

    public PublicPagesTests(WebFactory factory, IndexableWebFactory indexable)
    {
        _factory = factory;
        _indexable = indexable;
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\" value=\"([^\"]+)\"")]
    private static partial Regex AntiforgeryField();

    /// <summary>Silinmiş və ya müddəti bitmiş elan (API null qaytarır) axtarış sistemlərinə 404 kimi gedir.</summary>
    [Fact]
    public async Task MissingAnnouncement_Returns404_WithBrandedPage()
    {
        using var response = await _factory.CreateBrowser().GetAsync("/announcements/987654");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Contains("Elan tapılmadı", await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("/privacy", "Məxfilik siyasəti")]
    [InlineData("/faq", "Tez-tez verilən suallar")]
    [InlineData("/contact", "Bizə yazın")]
    public async Task InfoPages_Render_WithDescriptionAndPreviewTags(string path, string heading)
    {
        using var response = await _factory.CreateBrowser().GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains($"<h1>{heading}</h1>", html);
        Assert.Matches("<meta name=\"description\" content=\"[^\"]{40,}\"", html);
        Assert.Contains("<meta property=\"og:title\"", html);
        Assert.Contains("<meta property=\"og:image\" content=\"http://localhost/icons/og-image.jpg\"", html);
        Assert.Contains("<meta name=\"twitter:card\" content=\"summary_large_image\"", html);
        // Açıq ünvan konfiqurasiya olunmayıb — axtarış sistemləri üçün bağlıdır, önizləmə isə işləyir.
        Assert.Contains("<meta name=\"robots\" content=\"noindex, nofollow\"", html);
    }

    [Fact]
    public async Task IndexableHost_UsesCanonicalPublicUrls()
    {
        var html = await _indexable.CreateClient().GetStringAsync("/faq");

        Assert.Contains($"<link rel=\"canonical\" href=\"{IndexableWebFactory.PublicBaseUrl}/faq\"", html);
        Assert.Contains($"<meta property=\"og:image\" content=\"{IndexableWebFactory.PublicBaseUrl}/icons/og-image.jpg\"", html);
        Assert.Contains("<meta name=\"robots\" content=\"index, follow\"", html);
    }

    [Fact]
    public async Task Footer_ShowsTheUniversityPhoneAndEmail()
    {
        var html = await _factory.CreateBrowser().GetStringAsync("/");

        // Razor atributda «+» işarəsini &#x2B; kimi yazır — brauzer onu eyni cür oxuyur.
        Assert.Matches("href=\"tel:([+]|&#x2B;)994125391045\"", html);
        Assert.Contains("href=\"mailto:info@azmiu.edu.az\"", html);
        Assert.Contains("href=\"/privacy\"", html);
        Assert.Contains("href=\"/faq\"", html);
    }

    [Fact]
    public async Task Icons_AndFonts_AreServedLocally_WithoutACdn()
    {
        var client = _factory.CreateBrowser();
        using var page = await client.GetAsync("/login");
        var html = await page.Content.ReadAsStringAsync();
        var csp = page.Headers.GetValues("Content-Security-Policy").Single();

        Assert.DoesNotContain("cdnjs", html);
        Assert.DoesNotContain("cdnjs", csp);
        var css = Regex.Match(html, "href=\"(lib/fontawesome/css/all\\.min[^\"]*\\.css)\"").Groups[1].Value;
        Assert.NotEmpty(css);

        using var stylesheet = await client.GetAsync("/" + css);
        Assert.Equal(HttpStatusCode.OK, stylesheet.StatusCode);
        foreach (var font in new[] { "fa-solid-900", "fa-regular-400", "fa-brands-400" })
        {
            using var file = await client.GetAsync($"/lib/fontawesome/webfonts/{font}.woff2");
            Assert.Equal(HttpStatusCode.OK, file.StatusCode);
        }
    }

    [Fact]
    public async Task Pwa_ManifestIconsAndServiceWorker_AreServed()
    {
        var client = _factory.CreateBrowser();
        var html = await client.GetStringAsync("/");
        Assert.Contains("<link rel=\"manifest\" href=\"manifest.webmanifest\"", html);
        Assert.Contains("<link rel=\"apple-touch-icon\" href=\"icons/apple-touch-icon.png\"", html);

        using var manifest = await client.GetAsync("/manifest.webmanifest");
        Assert.Equal(HttpStatusCode.OK, manifest.StatusCode);
        Assert.Equal("application/manifest+json", manifest.Content.Headers.ContentType!.MediaType);

        using var json = JsonDocument.Parse(await manifest.Content.ReadAsStringAsync());
        Assert.Equal("standalone", json.RootElement.GetProperty("display").GetString());
        foreach (var icon in json.RootElement.GetProperty("icons").EnumerateArray())
        {
            using var file = await client.GetAsync(icon.GetProperty("src").GetString());
            Assert.Equal(HttpStatusCode.OK, file.StatusCode);
            Assert.Equal("image/png", file.Content.Headers.ContentType!.MediaType);
        }

        foreach (var path in new[] { "/sw.js", "/offline.html", "/icons/og-image.jpg" })
        {
            using var file = await client.GetAsync(path);
            Assert.Equal(HttpStatusCode.OK, file.StatusCode);
        }
    }

    [Fact]
    public async Task ContactForm_HoneypotAndMissingToken_NeverReachTheApi()
    {
        var client = _factory.CreateBrowser();
        var page = await client.GetStringAsync("/contact");
        var token = AntiforgeryField().Match(page).Groups[1].Value;

        // Bot honeypot-u doldurur: «göndərildi» görür, API-yə heç nə getmir (API burada əlçatmazdır — 500 olmazdı).
        using var bot = await client.PostAsync("/contact/send", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["website"] = "http://spam.example",
            ["name"] = "Bot",
            ["email"] = "bot@example.com",
            ["subject"] = "Spam",
            ["message"] = "Spam spam spam spam"
        }));
        Assert.Equal(HttpStatusCode.Redirect, bot.StatusCode);
        Assert.Equal("/contact?sent=1", bot.Headers.Location!.OriginalString);

        using var forged = await _factory.CreateBrowser().PostAsync("/contact/send", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["name"] = "Kimsə",
            ["email"] = "a@example.com"
        }));
        Assert.Equal(HttpStatusCode.Redirect, forged.StatusCode);
        Assert.StartsWith("/contact?error=", forged.Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task Sitemap_ListsTheNewPublicPages_AndRobotsHidesPrivateFiles()
    {
        var client = _indexable.CreateClient();
        var sitemap = XDocument.Parse(await client.GetStringAsync("/sitemap.xml"));
        var locations = sitemap.Descendants(XName.Get("loc", "http://www.sitemaps.org/schemas/sitemap/0.9")).Select(l => l.Value).ToList();

        foreach (var path in new[] { "/faq", "/contact", "/privacy" })
            Assert.Contains($"{IndexableWebFactory.PublicBaseUrl}{path}", locations);

        var robots = await client.GetStringAsync("/robots.txt");
        Assert.Contains("Disallow: /calendar/mine.ics", robots);
        Assert.Contains("Disallow: /contact/send", robots);
    }
}
