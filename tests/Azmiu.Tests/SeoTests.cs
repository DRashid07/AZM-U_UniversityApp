extern alias webapp;

using System.Net;
using System.Xml.Linq;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Azmiu.Tests;

/// <summary>Açıq ünvan konfiqurasiya olunmuş host — indeksləməyə icazə verilir.</summary>
public class IndexableWebFactory : WebApplicationFactory<webapp::Program>
{
    public const string PublicBaseUrl = "https://portal.azmiu.test";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("ApiBaseUrl", "http://127.0.0.1:9");
        builder.UseSetting("Seo:PublicBaseUrl", PublicBaseUrl);
    }
}

public class SeoTests : IClassFixture<WebFactory>, IClassFixture<IndexableWebFactory>
{
    private static readonly XNamespace Ns = "http://www.sitemaps.org/schemas/sitemap/0.9";

    private readonly WebFactory _default;
    private readonly IndexableWebFactory _indexable;

    public SeoTests(WebFactory defaultFactory, IndexableWebFactory indexable)
    {
        _default = defaultFactory;
        _indexable = indexable;
    }

    /// <summary>Açıq ünvan verilməyibsə (test/önizləmə hostu) sayt tamamilə indeksləmədən kənardadır.</summary>
    [Fact]
    public async Task WithoutPublicBaseUrl_EverythingIsDisallowed()
    {
        var client = _default.CreateClient();

        var robots = await client.GetStringAsync("/robots.txt");
        using var sitemap = await client.GetAsync("/sitemap.xml");

        Assert.Contains("User-agent: *", robots);
        Assert.Contains("Disallow: /", robots);
        Assert.DoesNotContain("Sitemap:", robots);
        Assert.Equal(HttpStatusCode.NotFound, sitemap.StatusCode);
    }

    [Fact]
    public async Task Robots_HidesPrivateAreasAndPointsToSitemap()
    {
        var robots = await _indexable.CreateClient().GetStringAsync("/robots.txt");

        Assert.Contains($"Sitemap: {IndexableWebFactory.PublicBaseUrl}/sitemap.xml", robots);
        foreach (var path in new[] { "/admin", "/security", "/login", "/account/", "/announcements/new" })
            Assert.Contains($"Disallow: {path}", robots);

        // «Disallow: /» yalnız indeksləmə söndürüləndə olmalıdır — burada sətir konkret yollarla bitir.
        Assert.DoesNotContain("Disallow: /\n", robots.Replace("\r", string.Empty));
    }

    /// <summary>API əlçatmaz olsa da sitemap statik ünvanlarla qayıdır (səhifə 500 vermir).</summary>
    [Fact]
    public async Task Sitemap_ListsPublicPages_EvenWhenApiIsDown()
    {
        using var response = await _indexable.CreateClient().GetAsync("/sitemap.xml");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/xml", response.Content.Headers.ContentType!.MediaType);

        var locations = XDocument.Parse(await response.Content.ReadAsStringAsync())
            .Descendants(Ns + "loc").Select(l => l.Value).ToList();

        Assert.Contains($"{IndexableWebFactory.PublicBaseUrl}/", locations);
        Assert.Contains($"{IndexableWebFactory.PublicBaseUrl}/announcements", locations);
        Assert.Contains($"{IndexableWebFactory.PublicBaseUrl}/schedule", locations);
        Assert.DoesNotContain(locations, l => l.Contains("/admin") || l.Contains("/login"));
    }
}
