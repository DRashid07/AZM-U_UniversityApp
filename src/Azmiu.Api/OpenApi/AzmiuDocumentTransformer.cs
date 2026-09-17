using System.Text.Json.Nodes;
using Azmiu.Api.Auth;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.Extensions.Options;
using Microsoft.OpenApi;

namespace Azmiu.Api.OpenApi;

/// <summary>Sənədin başlığı, təhlükəsizlik sxemi, ümumi xəta modelləri və teq qrupları.</summary>
internal sealed class AzmiuDocumentTransformer(
    IConfiguration configuration,
    IHostEnvironment environment,
    IOptions<JwtOptions> jwtOptions) : IOpenApiDocumentTransformer
{
    public Task TransformAsync(OpenApiDocument document, OpenApiDocumentTransformerContext context, CancellationToken cancellationToken)
    {
        var jwt = jwtOptions.Value;
        var docsOptions = ApiDocsOptions.Resolve(configuration, environment);

        document.Info = new OpenApiInfo
        {
            Title = "AZMİU tələbə portalı API",
            Version = "v1",
            Description = BuildDescription(jwt),
            Contact = new OpenApiContact { Name = "AZMİU" }
        };

        if (!string.IsNullOrWhiteSpace(docsOptions.PublicUrl))
            document.Servers = [new OpenApiServer { Url = docsOptions.PublicUrl.TrimEnd('/'), Description = "AZMİU API serveri" }];

        document.Components ??= new OpenApiComponents();
        document.Components.SecuritySchemes = new Dictionary<string, IOpenApiSecurityScheme>
        {
            ["BearerAuth"] = new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
                Description = $"`POST /api/Auth/login` cavabındakı `accessToken`. Müddəti {jwt.AccessTokenMinutes} dəqiqədir; "
                              + "bitdikdə `POST /api/Auth/refresh` ilə yenilənir. 2FA-nın ara tokeni burada qəbul olunmur."
            }
        };

        document.Components.Schemas ??= new Dictionary<string, IOpenApiSchema>();
        document.Components.Schemas["ErrorResponse"] = new OpenApiSchema
        {
            Type = JsonSchemaType.Object,
            Description = "Biznes xətası cavabı.",
            Properties = new Dictionary<string, IOpenApiSchema>
            {
                ["error"] = new OpenApiSchema { Type = JsonSchemaType.String, Description = "Xətanın istifadəçiyə göstərilən izahı (AZ)." },
                ["errors"] = new OpenApiSchema
                {
                    Type = JsonSchemaType.Array | JsonSchemaType.Null,
                    Items = new OpenApiSchema { Type = JsonSchemaType.String },
                    Description = "Əlavə xəta sətirləri (məsələn, Identity-nin parol qaydaları)."
                }
            }
        };
        document.Components.Schemas["ValidationProblemDetails"] = new OpenApiSchema
        {
            Type = JsonSchemaType.Object,
            Description = "ASP.NET Core model validasiyasının avtomatik 400 cavabı (RFC 9457).",
            Properties = new Dictionary<string, IOpenApiSchema>
            {
                ["type"] = new OpenApiSchema { Type = JsonSchemaType.String },
                ["title"] = new OpenApiSchema { Type = JsonSchemaType.String },
                ["status"] = new OpenApiSchema { Type = JsonSchemaType.Integer },
                ["errors"] = new OpenApiSchema
                {
                    Type = JsonSchemaType.Object,
                    AdditionalProperties = new OpenApiSchema
                    {
                        Type = JsonSchemaType.Array,
                        Items = new OpenApiSchema { Type = JsonSchemaType.String }
                    },
                    Description = "Sahə adına görə qruplaşdırılmış validasiya mesajları."
                },
                ["traceId"] = new OpenApiSchema { Type = JsonSchemaType.String }
            }
        };

        document.Tags = new HashSet<OpenApiTag>(
            ApiTagCatalog.Tags.Select(t => new OpenApiTag { Name = t.Name, Description = t.Description }));

        document.Extensions ??= new Dictionary<string, IOpenApiExtension>();
        document.Extensions["x-tagGroups"] = new JsonNodeExtension(new JsonArray(
            ApiTagCatalog.Groups.Select(g => (JsonNode)new JsonObject
            {
                ["name"] = g.Group,
                ["tags"] = new JsonArray(g.TagNames.Select(t => (JsonNode)t).ToArray())
            }).ToArray()));

        return Task.CompletedTask;
    }

    private static string BuildDescription(JwtOptions jwt) => $$"""
        AZMİU tələbə portalının REST API-si. Bütün biznes endpoint-ləri `/api` prefiksi altındadır, JSON qəbul edib JSON qaytarır.

        ## Autentifikasiya

        API JWT Bearer sxemi ilə qorunur:

        1. `POST /api/Auth/register` ilə qeydiyyat, sonra e-poçtdakı link `POST /api/Auth/confirm-email` ilə təsdiqlənir.
        2. `POST /api/Auth/login` cavabındakı `accessToken` ({{jwt.AccessTokenMinutes}} dəqiqə etibarlıdır) hər sorğuda `Authorization: Bearer <token>` başlığı ilə göndərilir.
        3. Token bitdikdə `POST /api/Auth/refresh` çağırılır. `refreshToken` {{jwt.RefreshTokenDays}} gün yaşayır və hər yenilənmədə rotasiya olunur (köhnəsi dərhal ləğv edilir).
        4. 2FA aktivdirsə `login` cavabı `requiresTwoFactor` + `twoFactorToken` qaytarır və axın `POST /api/Auth/login-2fa` ilə tamamlanır.

        Rollar: `Student` və `Admin`. Rol tələbi hər əməliyyatın `x-roles` genişlənməsində göstərilir (`authenticated` — istənilən daxil olmuş istifadəçi).

        **Ara token access token deyil.** 2FA-nın `twoFactorToken`-i ayrıca audience və `purpose` claim-i daşıyır; adi endpoint-lərdə istifadə edilsə token rədd olunur.

        ## Web (BFF) qatı

        Blazor Web qatı bu API-nin üstündə BFF kimi işləyir:

        - Brauzerdə yalnız sessiya cookie-si olur; JWT heç vaxt brauzerə verilmir.
        - Access/refresh tokenlər server tərəfdə (PostgreSQL token store) şifrələnmiş saxlanılır, `Authorization` başlığını Web qatı özü əlavə edir.
        - Web-in `/account/*` endpoint-ləri antiforgery tələb edir. Bu mexanizm yalnız Web qatına aiddir — API-nin özü cookie autentifikasiyası işlətmir.

        ## Xəta formatı

        | Status | Format | İzah |
        |---|---|---|
        | 400 | `ValidationProblemDetails` | Model validasiyası (`errors` sahə xəritəsi ilə) |
        | 400/401/403/404/409 | `ErrorResponse` | Biznes xətası: `{ "error": "..." }`, bəzən `errors` siyahısı ilə |
        | 429 | boş gövdə | Rate limit aşılıb |
        | 500 | boş gövdə | Gözlənilməz server xətası |

        ## Rate limiting

        - `auth` siyasəti: IP başına dəqiqədə 120 sorğu — bütün `Auth` endpoint-lərində.
        - `social` siyasəti: istifadəçi başına dəqiqədə 20 sorğu — elan yaratmada.

        ## Keşləmə

        Anonim GET cavabları (fakültələr, cədvəl, elanlar) output cache-də saxlanılır və məzmun dəyişəndə teqlə silinir.
        Daxil olmuş istifadəçinin sorğuları keşlənmir.

        ## Digər HTTP səthi

        - `GET /health/live`, `/health/ready`, `/health/startup` — konteyner probları (biznes API-si deyil).
        - `GET /openapi/v1.json` və `GET /scalar` — bu sənədin özü; produksiyada standart olaraq bağlıdır.
        - `robots.txt` və `sitemap.xml` ayrıca Web (Blazor) hostundadır.
        """;
}
