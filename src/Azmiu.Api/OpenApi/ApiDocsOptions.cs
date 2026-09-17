namespace Azmiu.Api.OpenApi;

/// <summary>
/// Sənədlərin açıq olub-olmaması. Standart: inkişafda açıq və hamı üçün, produksiyada bağlı;
/// produksiyada açılarsa yalnız Admin rolu görə bilir (<see cref="DocsGateway"/>).
/// </summary>
public sealed class ApiDocsOptions
{
    public const string SectionName = "ApiDocumentation";

    public bool? Enabled { get; set; }
    public string? Visibility { get; set; }
    public string? PublicUrl { get; set; }

    public bool IsAdminOnly => Visibility == "admin";

    public static ApiDocsOptions Resolve(IConfiguration config, IHostEnvironment env)
    {
        var options = config.GetSection(SectionName).Get<ApiDocsOptions>() ?? new ApiDocsOptions();

        if (bool.TryParse(config["API_DOCS_ENABLED"], out var enabledFlag))
            options.Enabled = enabledFlag;

        var visibilityEnv = config["API_DOCS_VISIBILITY"];
        if (!string.IsNullOrWhiteSpace(visibilityEnv))
            options.Visibility = visibilityEnv;

        var publicUrlEnv = config["API_PUBLIC_URL"];
        if (!string.IsNullOrWhiteSpace(publicUrlEnv))
            options.PublicUrl = publicUrlEnv;

        options.Enabled ??= env.IsDevelopment();
        options.Visibility = string.IsNullOrWhiteSpace(options.Visibility)
            ? (env.IsDevelopment() ? "public" : "admin")
            : options.Visibility.Trim().ToLowerInvariant();

        return options;
    }
}
