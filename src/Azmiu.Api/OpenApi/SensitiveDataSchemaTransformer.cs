using System.Text.Json.Nodes;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace Azmiu.Api.OpenApi;

/// <summary>
/// Parol sahələrini `format: password` + `writeOnly` edir, token/kod sahələrini isə `x-sensitive` ilə işarələyir —
/// sənəd nümunələrində bu dəyərlər açıq göstərilməsin.
/// </summary>
internal sealed class SensitiveDataSchemaTransformer : IOpenApiSchemaTransformer
{
    private static readonly HashSet<string> PasswordFields = new(StringComparer.OrdinalIgnoreCase)
    {
        "password", "confirmPassword", "currentPassword", "newPassword"
    };

    private static readonly HashSet<string> SensitiveFields = new(StringComparer.OrdinalIgnoreCase)
    {
        "accessToken", "refreshToken", "twoFactorToken", "code", "codes", "token", "sharedKey", "authenticatorUri"
    };

    public Task TransformAsync(OpenApiSchema schema, OpenApiSchemaTransformerContext context, CancellationToken cancellationToken)
    {
        if (schema.Properties is null)
            return Task.CompletedTask;

        foreach (var (name, property) in schema.Properties)
        {
            if (property is not OpenApiSchema concrete)
                continue;

            if (PasswordFields.Contains(name))
            {
                concrete.Format = "password";
                concrete.WriteOnly = true;
                concrete.Extensions ??= new Dictionary<string, IOpenApiExtension>();
                concrete.Extensions["x-sensitive"] = new JsonNodeExtension(JsonValue.Create(true));
            }
            else if (SensitiveFields.Contains(name))
            {
                concrete.Extensions ??= new Dictionary<string, IOpenApiExtension>();
                concrete.Extensions["x-sensitive"] = new JsonNodeExtension(JsonValue.Create(true));
            }
        }

        return Task.CompletedTask;
    }
}
