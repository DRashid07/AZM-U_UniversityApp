using System.Security.Claims;
using Azmiu.Shared.Academic;
using Azmiu.Shared.Dtos.Announcements;
using Azmiu.Shared.Dtos.Schedule;
using Microsoft.Extensions.Caching.Memory;

namespace Azmiu.Web.Services;

/// <summary>
/// Başlıq menyusunun məlumatı: bu həftənin növü və elan sayları. Başlıq hər səhifədə çəkilir (interaktiv səhifədə
/// iki dəfə — prerender və dövrə), API-nin output cache-i isə yalnız anonim sorğulara işləyir. Ona görə nəticə
/// Web-də qısa müddət saxlanılır: həftə hamı üçün eynidir, saylar isə istifadəçiyə görədir («Mənim elanlarım»).
/// </summary>
public class SiteHeaderData
{
    private static readonly TimeSpan WeekLifetime = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan CountsLifetime = TimeSpan.FromSeconds(60);

    private readonly IMemoryCache _cache;
    private readonly ScheduleApiClient _schedule;
    private readonly AnnouncementApiClient _announcements;

    public SiteHeaderData(IMemoryCache cache, ScheduleApiClient schedule, AnnouncementApiClient announcements)
    {
        _cache = cache;
        _schedule = schedule;
        _announcements = announcements;
    }

    /// <summary>Bu günün həftəsi. Açar tarixi də saxlayır ki, gecəyarısı yeni həftə dərhal görünsün.</summary>
    public async Task<WeekInfoDto?> WeekAsync(CancellationToken ct = default)
    {
        var key = "header:week:" + AzClock.Today.ToString("yyyy-MM-dd");
        if (_cache.TryGetValue(key, out WeekInfoDto? cached))
            return cached;

        var week = await _schedule.GetWeekAsync(ct: ct);
        // API cavab verməyibsə yadda saxlanılmır — növbəti səhifədə yenidən soruşulur.
        if (week is not null)
            _cache.Set(key, week, WeekLifetime);
        return week;
    }

    public async Task<AnnouncementOverviewDto?> CountsAsync(ClaimsPrincipal user, CancellationToken ct = default)
    {
        var key = CountsKey(user);
        if (_cache.TryGetValue(key, out AnnouncementOverviewDto? cached))
            return cached;

        var counts = await _announcements.GetOverviewAsync(ct);
        if (counts is not null)
            _cache.Set(key, counts, CountsLifetime);
        return counts;
    }

    /// <summary>İstifadəçi elan yaradanda «Mənim elanlarım» sayı bir dəqiqə köhnə qalmasın.</summary>
    public void Forget(ClaimsPrincipal user) => _cache.Remove(CountsKey(user));

    private static string CountsKey(ClaimsPrincipal user) =>
        "header:counts:" + (user.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "anon");
}
