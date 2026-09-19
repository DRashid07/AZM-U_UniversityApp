namespace Azmiu.Web.Seo;

/// <summary>
/// Sitemap və robots.txt üçün mütləq ünvan. Konfiqurasiyada <c>Seo:PublicBaseUrl</c> varsa o,
/// yoxdursa cari sorğunun sxem+hostu istifadə olunur (proxy başlıqları artıq emal olunub).
/// </summary>
public class SeoUrlService
{
    private readonly string? _configuredBaseUrl;
    private readonly bool? _indexingOverride;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private string? _resolvedBaseUrl;

    public SeoUrlService(IConfiguration configuration, IHttpContextAccessor httpContextAccessor)
    {
        _configuredBaseUrl = NormalizeBaseUrl(configuration["Seo:PublicBaseUrl"]);
        _indexingOverride = configuration.GetValue<bool?>("Seo:IndexingEnabled");
        _httpContextAccessor = httpContextAccessor;
    }

    public static string? NormalizeBaseUrl(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            throw new InvalidOperationException("Konfiqurasiyadakı 'Seo:PublicBaseUrl' mütləq http/https ünvanı olmalıdır.");

        return value.TrimEnd('/');
    }

    /// <summary>Konfiqurasiyada açıq ünvan verilibmi — indeksləmənin standart dəyəri buna baxır.</summary>
    public bool HasConfiguredBaseUrl => _configuredBaseUrl is not null;

    /// <summary>
    /// Axtarış sistemləri saytı indeksləyə bilərmi: açıq ünvan konfiqurasiya olunmayıbsa (müvəqqəti test hostu)
    /// yox. <c>Seo:IndexingEnabled</c> bunu əl ilə dəyişir. Link önizləməsinə (WhatsApp, Telegram) təsir etmir.
    /// </summary>
    public bool IndexingEnabled => _indexingOverride ?? HasConfiguredBaseUrl;

    public string BaseUrl
    {
        get
        {
            if (_configuredBaseUrl is not null)
                return _configuredBaseUrl;

            if (_resolvedBaseUrl is null)
            {
                var request = _httpContextAccessor.HttpContext?.Request;
                if (request is not null)
                    _resolvedBaseUrl = $"{request.Scheme}://{request.Host}";
            }

            return _resolvedBaseUrl ?? string.Empty;
        }
    }

    public string Absolute(string pathOrUrl)
    {
        if (string.IsNullOrWhiteSpace(pathOrUrl))
            return BaseUrl + "/";

        if (Uri.TryCreate(pathOrUrl, UriKind.Absolute, out _))
            return pathOrUrl;

        return BaseUrl + (pathOrUrl.StartsWith('/') ? pathOrUrl : "/" + pathOrUrl);
    }
}
