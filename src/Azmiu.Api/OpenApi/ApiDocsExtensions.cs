using Azmiu.Api.Auth;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.OpenApi;
using Scalar.AspNetCore;

namespace Azmiu.Api.OpenApi;

public static class ApiDocsExtensions
{
    public static IServiceCollection AddAzmiuApiDocs(this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        services.AddOpenApi("v1", options =>
        {
            options.OpenApiVersion = OpenApiSpecVersion.OpenApi3_1;
            options.AddDocumentTransformer<AzmiuDocumentTransformer>();
            options.AddOperationTransformer<AzmiuOperationTransformer>();
            options.AddSchemaTransformer<SensitiveDataSchemaTransformer>();
        });

        var gating = ApiDocsOptions.Resolve(configuration, environment);
        if (!environment.IsDevelopment() && gating.Enabled == true && gating.IsAdminOnly)
            services.AddDocsGatewayAuthentication();

        return services;
    }

    public static void MapAzmiuApiDocs(this WebApplication app)
    {
        var options = ApiDocsOptions.Resolve(app.Configuration, app.Environment);
        if (options.Enabled != true)
            return;

        app.Use(async (context, next) =>
        {
            if (context.Request.Path.StartsWithSegments("/scalar")
                || context.Request.Path.StartsWithSegments("/openapi")
                || context.Request.Path.StartsWithSegments("/docs-assets")
                || context.Request.Path.StartsWithSegments("/docs-login"))
            {
                context.Response.Headers["X-Robots-Tag"] = "noindex, nofollow";
                context.Response.Headers.CacheControl = "no-store";
            }
            await next();
        });

        var openApi = app.MapOpenApi("/openapi/{documentName}.json");

        var themeFile = Path.Combine(AppContext.BaseDirectory, "OpenApi", "scalar-theme.css");
        var customCss = File.Exists(themeFile) ? File.ReadAllText(themeFile) : string.Empty;

        // Scalar `Favicon` dəyərini yalnız səhifəyə yazır — faylı özümüz veririk.
        // Yol `/scalar/...` altında OLMAMALIDIR: Scalar orada öz endpoint-ini qurur və marşrutlar toqquşur.
        var faviconFile = Path.Combine(AppContext.BaseDirectory, "OpenApi", "docs-favicon.svg");
        var favicon = app.MapGet("/docs-assets/favicon.svg", () =>
            File.Exists(faviconFile)
                ? Results.File(faviconFile, "image/svg+xml")
                : Results.NotFound());
        favicon.ExcludeFromDescription();

        var scalar = app.MapScalarApiReference("/scalar", o =>
        {
            o.Title = "AZMİU API Reference";
            o.Layout = ScalarLayout.Modern;
            o.ShowOperationId = true;
            o.HideModels = false;
            o.HideSearch = false;
            o.HideTestRequestButton = false;
            o.DefaultHttpClient = new(ScalarTarget.CSharp, ScalarClient.HttpClient);
            o.SchemaPropertyOrder = PropertyOrder.Preserve;
            o.DefaultFonts = false;
            o.PersistentAuthentication = false;
            o.Telemetry = false;
            o.Agent = new ScalarAgentOptions { Disabled = true };
            o.Mcp = new ScalarMcpOptions { Disabled = true };
            o.ShowDeveloperTools = DeveloperToolsVisibility.Never;
            o.CustomCss = customCss;
            o.Favicon = "/docs-assets/favicon.svg";
            o.Authentication = new ScalarAuthenticationOptions { PreferredSecuritySchemes = ["BearerAuth"] };
            o.AddDocument("v1", "AZMİU API", "/openapi/{documentName}.json", isDefault: true);
        });

        if (!app.Environment.IsDevelopment() && options.IsAdminOnly)
        {
            void RequireAdmin(IEndpointConventionBuilder endpoint) =>
                endpoint.RequireAuthorization(policy => policy
                    .AddAuthenticationSchemes(JwtBearerDefaults.AuthenticationScheme, DocsGateway.CookieScheme)
                    .RequireRole(Roles.Admin));

            RequireAdmin(openApi);
            RequireAdmin(scalar);
            RequireAdmin(favicon);

            app.MapDocsLogin();
        }
    }
}
