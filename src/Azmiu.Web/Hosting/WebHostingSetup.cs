using System.Security.Cryptography;
using Azure.Identity;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;

namespace Azmiu.Web.Hosting;

/// <summary>V7-dəki WebHostingSetup-un AZMİU versiyası: proxy başlıqları, CSP və Data Protection açarları.</summary>
public static class WebHostingSetup
{
    public const string CspNonceKey = "csp-nonce";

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

    /// <summary>
    /// Hər cavaba yeni nonce: inline skriptlər (tema, importmap) yalnız nonce ilə işləyir, səhifəyə düşən yad skript isə yox.
    /// Şriftlər və ikonlar (Font Awesome) saytın özündən gəlir — heç bir xarici mənbəyə icazə verilmir.
    /// </summary>
    public static IApplicationBuilder UseSecurityHeaders(this IApplicationBuilder app) =>
        app.Use(async (context, next) =>
        {
            // base64url: "+" və "/" olmur — atributda HTML escape olunmur, CSP sintaksisinə də uyğundur.
            var nonce = Microsoft.AspNetCore.WebUtilities.WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(16));
            context.Items[CspNonceKey] = nonce;

            context.Response.OnStarting(() =>
            {
                // Blazor circuit eyni hosta WebSocket açır; köhnə Safari 'self'-i ws:// üçün saymır.
                var socket = (context.Request.IsHttps ? "wss://" : "ws://") + context.Request.Host;

                var headers = context.Response.Headers;
                headers.XContentTypeOptions = "nosniff";
                headers.XFrameOptions = "DENY";
                headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
                headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=(), payment=()";
                headers["Content-Security-Policy"] = string.Join("; ",
                    "default-src 'self'",
                    $"script-src 'self' 'nonce-{nonce}'",
                    "style-src 'self' 'unsafe-inline'",
                    "font-src 'self' data:",
                    // blob: — Blazor InputFile şəkli kiçildəndə (RequestImageFileAsync) onu blob ünvanından <img>-ə yükləyir.
                    "img-src 'self' data: blob:",
                    $"connect-src 'self' {socket}",
                    "frame-src 'none'",
                    "worker-src 'self'",
                    "manifest-src 'self'",
                    "object-src 'none'",
                    "base-uri 'self'",
                    "form-action 'self'",
                    "frame-ancestors 'none'");
                return Task.CompletedTask;
            });

            await next();
        });

    public static IServiceCollection AddAzmiuDataProtection(
        this IServiceCollection services, IConfiguration configuration, IHostEnvironment env, string appName = "Azmiu.Web")
    {
        // Cookie, antiforgery və Postgres-dəki sessiya tokenləri bu açarlarla şifrələnir — restartda itməməlidir.
        var dp = services.AddDataProtection().SetApplicationName(appName);

        var blobUri = configuration["DataProtection:BlobUri"];
        if (!string.IsNullOrWhiteSpace(blobUri))
        {
            var credential = new DefaultAzureCredential();
            dp.PersistKeysToAzureBlobStorage(new Uri(blobUri), credential);

            var keyVaultKeyUri = configuration["DataProtection:KeyVaultKeyUri"];
            if (!string.IsNullOrWhiteSpace(keyVaultKeyUri))
                dp.ProtectKeysWithAzureKeyVault(new Uri(keyVaultKeyUri), credential);
            return services;
        }

        var fileSystemPath = configuration["DataProtection:FileSystemPath"];
        if (!string.IsNullOrWhiteSpace(fileSystemPath))
        {
            dp.PersistKeysToFileSystem(new DirectoryInfo(fileSystemPath));
            return services;
        }

        if (!env.IsDevelopment() && !(configuration.GetValue<bool?>("DataProtection:AllowEphemeralKeys") ?? false))
        {
            throw new InvalidOperationException(
                "DataProtection:BlobUri (Azure) və ya DataProtection:FileSystemPath (Docker volume) produksiya mühitində təyin olunmalıdır — " +
                "əks halda hər restartda bütün istifadəçilər çıxış edir və açıq formalar etibarsız olur. " +
                "Şüurlu istisna üçün DataProtection:AllowEphemeralKeys=true qoyun.");
        }

        return services;
    }

    private static bool IsForwardingEnabled(IConfiguration configuration, IHostEnvironment env) =>
        configuration.GetValue<bool?>("ForwardedHeaders:Enabled") ?? !env.IsDevelopment();

    private static readonly string[] DefaultTrustedNetworks =
    {
        "127.0.0.1/8",
        "::1/128",
        "10.0.0.0/8",
        "172.16.0.0/12",
        "192.168.0.0/16",
        "fd00::/8"
    };

    private static void ApplyProxyTrust(ForwardedHeadersOptions options, IConfiguration configuration)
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
