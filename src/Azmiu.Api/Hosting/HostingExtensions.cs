using Microsoft.AspNetCore.HttpOverrides;

namespace Azmiu.Api.Hosting;

public static class HostingExtensions
{
    public static IServiceCollection AddForwardedHeadersSupport(this IServiceCollection services, IConfiguration configuration, IHostEnvironment env)
    {
        if (!(configuration.GetValue<bool?>("ForwardedHeaders:Enabled") ?? !env.IsDevelopment()))
            return services;

        services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedHost;
            options.ForwardLimit = configuration.GetValue<int?>("ForwardedHeaders:ForwardLimit") ?? 1;
        });

        return services;
    }

    public static IApplicationBuilder UseForwardedHeadersSupport(this IApplicationBuilder app, IConfiguration configuration, IHostEnvironment env) =>
        (configuration.GetValue<bool?>("ForwardedHeaders:Enabled") ?? !env.IsDevelopment()) ? app.UseForwardedHeaders() : app;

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
}
