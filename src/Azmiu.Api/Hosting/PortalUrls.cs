namespace Azmiu.Api.Hosting;

/// <summary>Məktublardakı linklər üçün Web tətbiqinin ünvanı (<c>Web:BaseUrl</c>).</summary>
public sealed class PortalUrls
{
    public PortalUrls(IConfiguration configuration)
    {
        var baseUrl = configuration["Web:BaseUrl"];
        Base = (string.IsNullOrWhiteSpace(baseUrl) ? "http://localhost:5387" : baseUrl).TrimEnd('/');
    }

    public string Base { get; }

    /// <summary>Portal daxilindəki yol (<c>/cloud</c>) → tam ünvan.</summary>
    public string Absolute(string? path) =>
        string.IsNullOrWhiteSpace(path) ? Base : Base + (path.StartsWith('/') ? path : "/" + path);
}
