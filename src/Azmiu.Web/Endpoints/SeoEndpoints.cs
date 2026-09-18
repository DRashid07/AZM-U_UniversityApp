using System.Text;
using System.Xml.Linq;
using Azmiu.Shared.Dtos.Announcements;
using Azmiu.Web.Seo;
using Azmiu.Web.Services;
using Microsoft.Extensions.Caching.Memory;

namespace Azmiu.Web.Endpoints;

/// <summary>
/// robots.txt və sitemap.xml. Portalın açıq səthi azdır (ana səhifə, elanlar, cədvəl, qaydalar) —
/// hesab və idarəetmə səhifələri robotlara qadağandır.
/// </summary>
public static class SeoEndpoints
{
    private const string AnnouncementsCacheKey = "seo:sitemap:announcements";
    private const int MaxAnnouncements = 200;
    private const int ApiPageSize = 50;
    private static readonly TimeSpan CacheTtl = TimeSpan.FromMinutes(10);

    private static readonly XNamespace Ns = "http://www.sitemaps.org/schemas/sitemap/0.9";

    private static readonly (string Path, string ChangeFreq, string Priority)[] StaticUrls =
    {
        ("/", "daily", "1.0"),
        ("/announcements", "daily", "0.9"),
        ("/schedule", "weekly", "0.8"),
        ("/terms", "yearly", "0.3")
    };

    private static readonly string[] DisallowedPaths =
    {
        "/admin", "/cloud", "/security", "/profile", "/notifications", "/choose-group", "/login", "/login-2fa", "/register",
        "/confirm-email", "/confirm-email-change", "/reset-password", "/forgot-password",
        "/announcements/new", "/not-found", "/forbidden", "/Error",
        "/account/", "/health"
    };

    public static void MapSeoEndpoints(this WebApplication app)
    {
        app.MapGet("/robots.txt", (IConfiguration config, SeoUrlService seoUrls) =>
        {
            var sb = new StringBuilder();
            sb.AppendLine("User-agent: *");

            if (!IndexingEnabled(config, seoUrls))
            {
                // Test/önizləmə mühiti: açıq ünvan təyin olunmayıbsa sayt indeksləmədən tam kənarda qalır.
                sb.AppendLine("Disallow: /");
            }
            else
            {
                foreach (var path in DisallowedPaths)
                    sb.AppendLine($"Disallow: {path}");
                sb.AppendLine("Disallow: /*?*search=");
                sb.AppendLine("Disallow: /*?*token=");
                sb.AppendLine();
                sb.AppendLine($"Sitemap: {seoUrls.BaseUrl}/sitemap.xml");
            }

            return Results.Text(sb.ToString(), "text/plain; charset=utf-8");
        }).ExcludeFromDescription();

        app.MapGet("/sitemap.xml", async (
            IConfiguration config,
            SeoUrlService seoUrls,
            AnnouncementApiClient announcements,
            IMemoryCache cache,
            CancellationToken ct) =>
        {
            if (!IndexingEnabled(config, seoUrls))
                return Results.NotFound();

            var baseUrl = seoUrls.BaseUrl;
            var items = await GetAnnouncementsAsync(announcements, cache, ct);

            var urlSet = new XElement(Ns + "urlset",
                StaticUrls.Select(u => new XElement(Ns + "url",
                    new XElement(Ns + "loc", baseUrl + u.Path),
                    new XElement(Ns + "changefreq", u.ChangeFreq),
                    new XElement(Ns + "priority", u.Priority))));

            foreach (var item in items)
            {
                urlSet.Add(new XElement(Ns + "url",
                    new XElement(Ns + "loc", $"{baseUrl}/announcements/{item.Id}"),
                    new XElement(Ns + "lastmod", item.CreatedAt.ToUniversalTime().ToString("yyyy-MM-dd")),
                    new XElement(Ns + "changefreq", "monthly"),
                    new XElement(Ns + "priority", item.IsPinned ? "0.7" : "0.5")));
            }

            return XmlResult(urlSet);
        }).ExcludeFromDescription();
    }

    /// <summary>Açıq ünvan konfiqurasiya olunmayıbsa (məsələn, müvəqqəti test hostu) indeksləmə söndürülü sayılır.</summary>
    private static bool IndexingEnabled(IConfiguration config, SeoUrlService seoUrls) =>
        config.GetValue<bool?>("Seo:IndexingEnabled") ?? seoUrls.HasConfiguredBaseUrl;

    private static async Task<IReadOnlyList<AnnouncementDto>> GetAnnouncementsAsync(
        AnnouncementApiClient announcements, IMemoryCache cache, CancellationToken ct)
    {
        if (cache.TryGetValue(AnnouncementsCacheKey, out IReadOnlyList<AnnouncementDto>? cached) && cached is not null)
            return cached;

        var collected = new List<AnnouncementDto>();
        for (var page = 1; collected.Count < MaxAnnouncements; page++)
        {
            var result = await announcements.ListAsync(
                new AnnouncementListRequest { Page = page, PageSize = ApiPageSize }, ct);

            if (result is null || result.Items.Count == 0)
                break;

            collected.AddRange(result.Items);
            if (!result.HasNext)
                break;
        }

        // API əlçatmaz olsa boş siyahı qısa müddət saxlanılır: sitemap 500 vermir, statik ünvanlar yenə qayıdır.
        IReadOnlyList<AnnouncementDto> items = collected.Take(MaxAnnouncements).ToList();
        cache.Set(AnnouncementsCacheKey, items, collected.Count == 0 ? TimeSpan.FromMinutes(1) : CacheTtl);
        return items;
    }

    private static IResult XmlResult(XElement root)
    {
        var document = new XDocument(new XDeclaration("1.0", "utf-8", null), root);
        return Results.Text(document.ToString(), "application/xml; charset=utf-8");
    }
}
