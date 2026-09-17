using Microsoft.AspNetCore.HttpOverrides;

namespace Azmiu.Api.Hosting;

public static class HostingExtensions
{
    public static IServiceCollection AddForwardedHeadersSupport(this IServiceCollection services, IConfiguration configuration, IHostEnvironment env)
    {
        if (!IsForwardingEnabled(configuration, env))
            return services;

        services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedHost;
            options.ForwardLimit = configuration.GetValue<int?>("ForwardedHeaders:ForwardLimit") ?? 1;
            ApplyProxyTrust(options, configuration);
        });

        return services;
    }

    public static IApplicationBuilder UseForwardedHeadersSupport(this IApplicationBuilder app, IConfiguration configuration, IHostEnvironment env) =>
        IsForwardingEnabled(configuration, env) ? app.UseForwardedHeaders() : app;

    public static IApplicationBuilder UseSecurityHeaders(this IApplicationBuilder app) =>
        app.Use(async (context, next) =>
        {
            var headers = context.Response.Headers;
            headers.XContentTypeOptions = "nosniff";
            headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
            headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=(), payment=()";
            headers.XFrameOptions = "DENY";
            await next();
        });

    private static bool IsForwardingEnabled(IConfiguration configuration, IHostEnvironment env) =>
        configuration.GetValue<bool?>("ForwardedHeaders:Enabled") ?? !env.IsDevelopment();

    // V7 kimi: yalnız etibarlı şəbəkədən gələn X-Forwarded-* başlıqları qəbul olunur, əks halda istənilən
    // müştəri öz IP-sini dəyişib rate limiti keçə bilərdi. Container Apps-də proxy ünvanı sabit olmadığı üçün
    // Bicep ForwardedHeaders__TrustAllProxies=true verir (ingress-dən başqa yol yoxdur).
    private static readonly string[] DefaultTrustedNetworks =
    {
        "127.0.0.1/8",
        "::1/128",
        "10.0.0.0/8",
        "172.16.0.0/12",
        "192.168.0.0/16",
        "fd00::/8"
    };

    internal static void ApplyProxyTrust(ForwardedHeadersOptions options, IConfiguration configuration)
    {
        options.KnownIPNetworks.Clear();
        options.KnownProxies.Clear();

        if (configuration.GetValue<bool?>("ForwardedHeaders:TrustAllProxies") ?? false)
            return;

        foreach (var proxy in ReadList(configuration, "ForwardedHeaders:KnownProxies"))
        {
            if (System.Net.IPAddress.TryParse(proxy, out var address))
                options.KnownProxies.Add(address);
        }

        var networks = ReadList(configuration, "ForwardedHeaders:KnownNetworks");
        foreach (var network in networks.Length > 0 ? networks : DefaultTrustedNetworks)
        {
            if (System.Net.IPNetwork.TryParse(network, out var parsed))
                options.KnownIPNetworks.Add(parsed);
        }
    }

    private static string[] ReadList(IConfiguration configuration, string key)
    {
        var values = configuration.GetSection(key).Get<string[]>();
        if (values is { Length: > 0 })
            return values;

        var raw = configuration[key];
        return string.IsNullOrWhiteSpace(raw)
            ? Array.Empty<string>()
            : raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }
}
