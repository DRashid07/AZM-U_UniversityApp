using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.OpenApi;

namespace Azmiu.Api.OpenApi;

/// <summary>
/// Hər əməliyyata kataloqdakı mətni, rol tələbini və real status kodlarını yazır.
/// Kataloqda qeyd yoxdursa endpoint yenə sənədə düşür — sadəcə avtomatik mətnlə.
/// </summary>
internal sealed class AzmiuOperationTransformer : IOpenApiOperationTransformer
{
    public Task TransformAsync(OpenApiOperation operation, OpenApiOperationTransformerContext context, CancellationToken cancellationToken)
    {
        var relativePath = context.Description.RelativePath?.TrimEnd('/') ?? string.Empty;
        var key = $"{context.Description.HttpMethod} /{relativePath}";

        ApiDocCatalog.All.TryGetValue(key, out var doc);

        var metadata = context.Description.ActionDescriptor.EndpointMetadata;
        var allowAnonymous = metadata.OfType<IAllowAnonymous>().Any();
        var authorizeData = metadata.OfType<IAuthorizeData>().ToList();
        var secured = !allowAnonymous && authorizeData.Count > 0;
        var roles = secured
            ? authorizeData
                .SelectMany(a => (a.Roles ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                .Distinct()
                .ToList()
            : [];
        var rateLimited = metadata.OfType<EnableRateLimitingAttribute>().Any()
                          && !metadata.OfType<DisableRateLimitingAttribute>().Any();

        if (doc is not null)
        {
            operation.OperationId = doc.Id;
            operation.Summary = doc.Summary;
            if (!string.IsNullOrEmpty(doc.Description))
                operation.Description = doc.Description;
            if (doc.Deprecated)
                operation.Deprecated = true;
            operation.Tags = new HashSet<OpenApiTagReference> { new(doc.Tag, context.Document) };
        }

        operation.Responses ??= new OpenApiResponses();
        var responses = operation.Responses;

        IOpenApiResponse? removedOk = null;
        if (doc?.Remove is not null)
        {
            foreach (var status in doc.Remove)
            {
                var code = status.ToString();
                if (responses.TryGetValue(code, out var removed) && status == 200)
                    removedOk = removed;
                responses.Remove(code);
            }
        }

        if (doc?.Responses is not null)
        {
            foreach (var (status, description) in doc.Responses)
            {
                var code = status.ToString();
                if (responses.TryGetValue(code, out var existingRaw) && existingRaw is OpenApiResponse existing)
                {
                    existing.Description = description;
                }
                else if (status is >= 200 and < 300)
                {
                    responses[code] = new OpenApiResponse
                    {
                        Description = description,
                        Content = status != 204 && removedOk is OpenApiResponse moved ? moved.Content : null
                    };
                }
                else
                {
                    responses[code] = ErrorResponse(status, description, context.Document);
                }
            }
        }

        var hasBody = operation.RequestBody is not null;
        var hasQuery = operation.Parameters?.Any(p => p.In == ParameterLocation.Query) == true;
        if ((hasBody || hasQuery) && !responses.ContainsKey("400"))
            responses["400"] = ErrorResponse(400, "Validasiya və ya biznes qaydası xətası.", context.Document);

        if (secured)
        {
            if (!responses.ContainsKey("401"))
                responses["401"] = new OpenApiResponse { Description = "Token yoxdur, etibarsızdır və ya vaxtı bitib." };
            if (roles.Count > 0 && !responses.ContainsKey("403"))
                responses["403"] = ErrorResponse(403, "Bu əməliyyat üçün rolunuz kifayət etmir.", context.Document);
        }

        if (relativePath.Contains('{') && !responses.ContainsKey("404"))
            responses["404"] = ErrorResponse(404, "Resurs tapılmadı.", context.Document);

        if (rateLimited && !responses.ContainsKey("429"))
            responses["429"] = new OpenApiResponse { Description = "Rate limit aşılıb. Bir az sonra yenidən cəhd edin (gövdəsiz cavab)." };

        if (!responses.ContainsKey("500"))
            responses["500"] = new OpenApiResponse { Description = "Gözlənilməz server xətası (gövdəsiz cavab)." };

        if (secured)
        {
            operation.Security =
            [
                new OpenApiSecurityRequirement
                {
                    [new OpenApiSecuritySchemeReference("BearerAuth", context.Document)] = new List<string>()
                }
            ];
            operation.Extensions ??= new Dictionary<string, IOpenApiExtension>();
            operation.Extensions["x-roles"] = new JsonNodeExtension(
                roles.Count > 0
                    ? new JsonArray(roles.Select(r => (JsonNode)r).ToArray())
                    : new JsonArray("authenticated"));
        }

        return Task.CompletedTask;
    }

    private static OpenApiResponse ErrorResponse(int status, string description, OpenApiDocument? document)
    {
        var content = new Dictionary<string, OpenApiMediaType>
        {
            ["application/json"] = new() { Schema = new OpenApiSchemaReference("ErrorResponse", document) }
        };
        if (status == 400)
            content["application/problem+json"] = new() { Schema = new OpenApiSchemaReference("ValidationProblemDetails", document) };

        return new OpenApiResponse { Description = description, Content = content };
    }
}
