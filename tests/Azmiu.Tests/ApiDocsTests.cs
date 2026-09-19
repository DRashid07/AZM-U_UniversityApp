using System.Net;
using System.Text.Json;
using Azmiu.Api.OpenApi;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;

namespace Azmiu.Tests;

public class ApiDocsTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory;

    public ApiDocsTests(ApiFactory factory) => _factory = factory;

    private async Task<JsonElement> GetDocumentAsync()
    {
        using var response = await _factory.CreateClient().GetAsync("/openapi/v1.json");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.Clone();
    }

    [Fact]
    public async Task Document_CarriesCatalogTextsAndTagGroups()
    {
        var document = await GetDocumentAsync();

        var login = document.GetProperty("paths").GetProperty("/api/Auth/login").GetProperty("post");
        Assert.Equal("auth_login", login.GetProperty("operationId").GetString());
        Assert.Equal("E-poçt və parolla giriş", login.GetProperty("summary").GetString());
        Assert.Contains("requiresTwoFactor", login.GetProperty("description").GetString());
        Assert.Equal("Autentifikasiya", login.GetProperty("tags")[0].GetString());

        Assert.True(document.GetProperty("components").GetProperty("securitySchemes").TryGetProperty("BearerAuth", out _));
        Assert.True(document.GetProperty("components").GetProperty("schemas").TryGetProperty("ErrorResponse", out _));
        Assert.Contains("Universitet", document.GetProperty("x-tagGroups").EnumerateArray()
            .Select(g => g.GetProperty("name").GetString()));
    }

    /// <summary>Qorunan əməliyyatlar rol tələbini və 401/403 cavablarını sənəddə göstərir.</summary>
    [Fact]
    public async Task SecuredOperations_DeclareRolesAndAuthResponses()
    {
        var document = await GetDocumentAsync();

        var audit = document.GetProperty("paths").GetProperty("/api/admin/audit").GetProperty("get");
        Assert.Equal("Admin", audit.GetProperty("x-roles")[0].GetString());
        Assert.True(audit.GetProperty("responses").TryGetProperty("401", out _));
        Assert.True(audit.GetProperty("responses").TryGetProperty("403", out _));
        Assert.Equal("BearerAuth", audit.GetProperty("security")[0].EnumerateObject().First().Name);

        var faculties = document.GetProperty("paths").GetProperty("/api/academic/faculties").GetProperty("get");
        Assert.False(faculties.TryGetProperty("security", out _));
        Assert.False(faculties.TryGetProperty("x-roles", out _));
    }

    /// <summary>Parol sahələri sənəddə write-only və `x-sensitive` işarəlidir.</summary>
    [Fact]
    public async Task SensitiveFields_AreMasked()
    {
        var document = await GetDocumentAsync();
        var schemas = document.GetProperty("components").GetProperty("schemas");

        var password = schemas.GetProperty("LoginRequest").GetProperty("properties").GetProperty("password");
        Assert.Equal("password", password.GetProperty("format").GetString());
        Assert.True(password.GetProperty("writeOnly").GetBoolean());
        Assert.True(password.GetProperty("x-sensitive").GetBoolean());

        var accessToken = schemas.GetProperty("AuthResponse").GetProperty("properties").GetProperty("accessToken");
        Assert.True(accessToken.GetProperty("x-sensitive").GetBoolean());
    }

    /// <summary>Hər endpoint-in kataloqda mətni var — yeni endpoint sənədsiz (avtomatik başlıqla) qalmasın.</summary>
    [Fact]
    public async Task EveryOperation_HasCatalogEntry()
    {
        var document = await GetDocumentAsync();
        var catalogIds = ApiDocCatalog.All.Values.Select(d => d.Id).ToHashSet(StringComparer.Ordinal);

        var missing = document.GetProperty("paths").EnumerateObject()
            .SelectMany(path => path.Value.EnumerateObject()
                .Where(op => !op.Value.TryGetProperty("operationId", out var id) || !catalogIds.Contains(id.GetString() ?? string.Empty))
                .Select(op => $"{op.Name.ToUpperInvariant()} {path.Name}"))
            .ToList();

        Assert.True(missing.Count == 0, "Kataloqda sənədi olmayan əməliyyatlar: " + string.Join(", ", missing));
    }

    [Fact]
    public async Task ScalarPage_IsServedAndNotIndexable()
    {
        using var response = await _factory.CreateClient().GetAsync("/scalar");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("noindex", response.Headers.GetValues("X-Robots-Tag").Single());
        Assert.Equal("no-store", response.Headers.CacheControl!.ToString());
    }
}

public class ApiDocsOptionsTests
{
    private sealed class FakeEnvironment(string name) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = name;
        public string ApplicationName { get; set; } = "Azmiu.Api";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private static ApiDocsOptions Resolve(string environment, params (string Key, string Value)[] settings) =>
        ApiDocsOptions.Resolve(
            new ConfigurationBuilder()
                .AddInMemoryCollection(settings.Select(s => new KeyValuePair<string, string?>(s.Key, s.Value)))
                .Build(),
            new FakeEnvironment(environment));

    [Fact]
    public void Production_ClosesDocsByDefault()
    {
        var options = Resolve(Environments.Production);

        Assert.False(options.Enabled);
        Assert.True(options.IsAdminOnly);
    }

    [Fact]
    public void Development_OpensDocsForEveryone()
    {
        var options = Resolve(Environments.Development);

        Assert.True(options.Enabled);
        Assert.False(options.IsAdminOnly);
    }

    /// <summary>Produksiyada sənədlər açılsa belə standart görünüş «admin»dir.</summary>
    [Fact]
    public void Production_EnabledByEnvironmentVariable_StaysAdminOnly()
    {
        var options = Resolve(Environments.Production, ("API_DOCS_ENABLED", "true"));

        Assert.True(options.Enabled);
        Assert.True(options.IsAdminOnly);
    }

    [Fact]
    public void VisibilityAndPublicUrl_CanBeOverridden()
    {
        var options = Resolve(Environments.Production,
            ("ApiDocumentation:Enabled", "true"),
            ("API_DOCS_VISIBILITY", "Public"),
            ("API_PUBLIC_URL", "https://api.azmiu.test"));

        Assert.True(options.Enabled);
        Assert.False(options.IsAdminOnly);
        Assert.Equal("https://api.azmiu.test", options.PublicUrl);
    }
}
