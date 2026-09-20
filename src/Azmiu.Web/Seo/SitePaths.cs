using Azmiu.Shared.Dtos.Announcements;
using Azmiu.Shared.Seo;

namespace Azmiu.Web.Seo;

/// <summary>
/// Səhifələrin kanonik ünvanları (V7 SeoSlug kimi): id yox, oxunaqlı slug. Köhnə id-li ünvanlar işləməyə davam edir,
/// səhifə açılanda kanonik ünvana yönləndirilir.
/// </summary>
public static class SitePaths
{
    /// <summary>Qrupun cədvəli: <c>/schedule/it-26-1</c>. Qrup kodu unikaldır, ona görə slug də unikaldır.</summary>
    public static string Schedule(string? groupCode, string? week = null)
    {
        var slug = Slugger.From(groupCode, string.Empty);
        var path = slug.Length == 0 ? "/schedule" : $"/schedule/{slug}";
        return string.IsNullOrWhiteSpace(week) ? path : $"{path}?week={week}";
    }

    /// <summary>Elan: slug varsa <c>/announcements/payiz-semestrinin-cedveli</c>, yoxsa köhnə id-li ünvan.</summary>
    public static string Announcement(int id, string? slug) =>
        Slugger.IsWellFormed(slug) ? $"/announcements/{slug}" : $"/announcements/{id}";

    public static string Announcement(AnnouncementDto item) => Announcement(item.Id, item.Slug);
}
