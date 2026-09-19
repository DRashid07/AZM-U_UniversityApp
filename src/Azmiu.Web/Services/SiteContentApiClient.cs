using System.Net.Http.Json;
using System.Text.Json;
using Azmiu.Shared.Dtos.SiteContent;
using Azmiu.Web.Auth;

namespace Azmiu.Web.Services;

/// <summary>Ana səhifənin məzmunu: oxu (hamı üçün) və admin panelindən redaktə.</summary>
public class SiteContentApiClient : ApiClientBase
{
    public const string Services = "services";
    public const string About = "about";
    public const string Testimonials = "testimonials";
    public const string Faq = "faq";

    public SiteContentApiClient(HttpClient http, BffTokenProvider tokens) : base(http, tokens)
    {
    }

    /// <summary>
    /// Tokensiz sorğu: məzmun hamı üçün eynidir, API onu keşdən verir (daxil olmuş istifadəçinin tokeni keşi söndürərdi).
    /// API cavab verməsə null — ana səhifə standart mətnlərlə açılır.
    /// </summary>
    public async Task<HomeContentDto?> GetHomeAsync(CancellationToken ct = default)
    {
        try
        {
            return await Http.GetFromJsonAsync<HomeContentDto>("api/site-content/home", ct);
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException)
        {
            return null;
        }
    }

    public Task<SiteContentAdminDto?> GetAdminAsync(CancellationToken ct = default) =>
        GetOrDefaultAsync<SiteContentAdminDto>("api/site-content", ct);

    public Task<ApiResult<bool>> SaveTextsAsync(SiteTextsDto texts, CancellationToken ct = default) =>
        SendForResultAsync<bool>(HttpMethod.Put, "api/site-content/texts", texts, ct);

    /// <summary>Siyahı elementi: id 0 — yeni (POST), əks halda redaktə (PUT).</summary>
    public Task<ApiResult<T>> SaveAsync<T>(string collection, int id, T item, CancellationToken ct = default) =>
        id > 0
            ? SendForResultAsync<T>(HttpMethod.Put, $"api/site-content/{collection}/{id}", item, ct)
            : SendForResultAsync<T>(HttpMethod.Post, $"api/site-content/{collection}", item, ct);

    public Task<ApiResult<bool>> DeleteAsync(string collection, int id, CancellationToken ct = default) =>
        SendForResultAsync<bool>(HttpMethod.Delete, $"api/site-content/{collection}/{id}", null, ct);
}
