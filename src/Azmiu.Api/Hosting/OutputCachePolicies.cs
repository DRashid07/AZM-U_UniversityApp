using Microsoft.AspNetCore.OutputCaching;
using Microsoft.Net.Http.Headers;

namespace Azmiu.Api.Hosting;

/// <summary>
/// Yalnız anonim GET cavabları keşlənir (Web qonaqlar üçün tokensiz müraciət edir). Admin və ya istifadəçi
/// dəyişiklik edəndə uyğun teq dərhal silinir — köhnə cədvəl göstərilmir.
/// </summary>
public static class OutputCachePolicies
{
    public const string Academic = "academic";
    public const string Schedule = "schedule";
    public const string Announcements = "announcements";
    public const string SiteContent = "site-content";

    public static IServiceCollection AddAzmiuOutputCache(this IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection("OutputCache");
        services.AddOutputCache(options =>
        {
            options.AddPolicy(Academic, policy => policy
                .With(IsAnonymous)
                .Expire(TimeSpan.FromSeconds(section.GetValue<int?>("AcademicSeconds") ?? 300))
                .Tag(Academic));

            options.AddPolicy(Schedule, policy => policy
                .With(IsAnonymous)
                .Expire(TimeSpan.FromSeconds(section.GetValue<int?>("ScheduleSeconds") ?? 60))
                .SetVaryByQuery("date", "week")
                .Tag(Schedule));

            options.AddPolicy(Announcements, policy => policy
                .With(IsAnonymous)
                .Expire(TimeSpan.FromSeconds(section.GetValue<int?>("AnnouncementsSeconds") ?? 30))
                .SetVaryByQuery("*")
                .Tag(Announcements));

            // Ana səhifənin məzmunu: admin dəyişəndə teq silinir; rəqəmlər (qrup, elan sayı) bir neçə dəqiqə köhnə qala bilər.
            options.AddPolicy(SiteContent, policy => policy
                .With(IsAnonymous)
                .Expire(TimeSpan.FromSeconds(section.GetValue<int?>("SiteContentSeconds") ?? 300))
                .Tag(SiteContent));
        });
        return services;
    }

    public static bool IsAnonymous(OutputCacheContext context)
    {
        var http = context.HttpContext;
        if (http.Request.Headers.ContainsKey(HeaderNames.Authorization))
            return false;

        return http.User?.Identity?.IsAuthenticated != true;
    }
}
