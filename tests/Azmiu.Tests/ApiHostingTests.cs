using System.Net;
using System.Net.Http.Json;
using Azmiu.Api.Hosting;
using Azmiu.Shared.Dtos.Academic;
using Azmiu.Shared.Dtos.Auth;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;

namespace Azmiu.Tests;

public class ApiHostingTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory;

    public ApiHostingTests(ApiFactory factory) => _factory = factory;

    [Theory]
    [InlineData("/health/live")]
    [InlineData("/health/ready")]
    [InlineData("/health/startup")]
    public async Task HealthEndpoints_AreHealthy(string path)
    {
        using var response = await _factory.CreateClient().GetAsync(path);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Responses_CarrySecurityHeaders()
    {
        using var response = await _factory.CreateClient().GetAsync("/api/academic/faculties");

        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("DENY", response.Headers.GetValues("X-Frame-Options").Single());
        Assert.Contains("camera=()", response.Headers.GetValues("Permissions-Policy").Single());
    }

    [Fact]
    public async Task Me_WithoutToken_IsUnauthorized()
    {
        using var response = await _factory.CreateClient().GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Login_UnknownEmailAndWrongPassword_LookTheSame()
    {
        var email = await _factory.CreateStudentAsync();
        var client = _factory.CreateClient();

        using var unknown = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest { Email = $"yox_{Guid.NewGuid():N}@test.azmiu", Password = "Passw0rd1" });
        using var wrong = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest { Email = email, Password = "Yanlis12345" });

        Assert.Equal(HttpStatusCode.Unauthorized, unknown.StatusCode);
        Assert.Equal(unknown.StatusCode, wrong.StatusCode);
        Assert.Equal(await ApiError.ReadAsync(unknown), await ApiError.ReadAsync(wrong));
    }

    /// <summary>Anonim cavab keşlənir, admin qrup yaradanda isə keş dərhal silinir — köhnə siyahı göstərilmir.</summary>
    [Fact]
    public async Task AdminChange_EvictsCachedFacultyList()
    {
        var anonymous = _factory.CreateClient();
        var before = await anonymous.GetFromJsonAsync<List<FacultyDto>>("/api/academic/faculties");
        var faculty = before!.First();

        var admin = await _factory.LoginAsync(_factory.CreateClient(), ApiFactory.AdminEmail, ApiFactory.AdminPassword);
        using var adminClient = _factory.CreateClient(admin.AccessToken);
        var code = "TST-" + Random.Shared.Next(1000, 9999);
        using var create = await adminClient.PostAsJsonAsync("/api/academic/groups", new CreateGroupRequest { Code = code, Course = 1, FacultyId = faculty.Id });
        Assert.Equal(HttpStatusCode.OK, create.StatusCode);

        var after = await anonymous.GetFromJsonAsync<List<FacultyDto>>("/api/academic/faculties");
        Assert.Contains(after!.Single(f => f.Id == faculty.Id).Groups, g => g.Code == code);
    }

    /// <summary>
    /// Produksiyada demo məlumat yoxdur: fakültələr yalnız admin tərəfindən yaradıla bilir, əks halda qrup da,
    /// tələbə qeydiyyatı da mümkün olmur.
    /// </summary>
    [Fact]
    public async Task Admin_CanCreateAndDeleteFaculty_ButStudentCannot()
    {
        var admin = await _factory.LoginAsync(_factory.CreateClient(), ApiFactory.AdminEmail, ApiFactory.AdminPassword);
        using var adminClient = _factory.CreateClient(admin.AccessToken);
        var student = await _factory.LoginAsync(_factory.CreateClient(), await _factory.CreateStudentAsync());
        using var studentClient = _factory.CreateClient(student.AccessToken);

        var name = "Test fakültəsi " + Guid.NewGuid().ToString("N")[..6];
        using var forbidden = await studentClient.PostAsJsonAsync("/api/academic/faculties", new CreateFacultyRequest { Name = name });
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);

        using var created = await adminClient.PostAsJsonAsync("/api/academic/faculties", new CreateFacultyRequest { Name = name });
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        var faculty = await created.Content.ReadFromJsonAsync<FacultyDto>();

        using var duplicate = await adminClient.PostAsJsonAsync("/api/academic/faculties", new CreateFacultyRequest { Name = name.ToUpperInvariant() });
        Assert.Equal(HttpStatusCode.BadRequest, duplicate.StatusCode);

        // Yeni fakültə anonim siyahıda da görünür (keş silinib).
        var faculties = await _factory.CreateClient().GetFromJsonAsync<List<FacultyDto>>("/api/academic/faculties");
        Assert.Contains(faculties!, f => f.Id == faculty!.Id);

        // Qrupu olan fakültə silinmir.
        using var group = await adminClient.PostAsJsonAsync("/api/academic/groups",
            new CreateGroupRequest { Code = "TST-" + Random.Shared.Next(100, 999), Course = 1, FacultyId = faculty!.Id });
        group.EnsureSuccessStatusCode();
        using var blocked = await adminClient.DeleteAsync($"/api/academic/faculties/{faculty.Id}");
        Assert.Equal(HttpStatusCode.BadRequest, blocked.StatusCode);

        var groupId = (await group.Content.ReadFromJsonAsync<GroupDto>())!.Id;
        (await adminClient.DeleteAsync($"/api/academic/groups/{groupId}")).EnsureSuccessStatusCode();
        using var deleted = await adminClient.DeleteAsync($"/api/academic/faculties/{faculty.Id}");
        Assert.Equal(HttpStatusCode.OK, deleted.StatusCode);
    }

    [Fact]
    public async Task AuthResponses_AreNotCompressed()
    {
        var client = _factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login")
        {
            Content = JsonContent.Create(new LoginRequest { Email = ApiFactory.AdminEmail, Password = ApiFactory.AdminPassword })
        };
        request.Headers.AcceptEncoding.ParseAdd("br, gzip");

        using var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Empty(response.Content.Headers.ContentEncoding);
    }
}

public class ProductionGuardTests
{
    private sealed class FakeEnvironment(string name) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = name;
        public string ApplicationName { get; set; } = "Azmiu.Api";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private static IConfiguration Config(params (string Key, string Value)[] values) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(values.ToDictionary(v => v.Key, v => (string?)v.Value))
            .Build();

    private static readonly (string, string)[] Valid =
    {
        ("Jwt:Key", "prod-key-0123456789-0123456789-0123456789"),
        ("Email:Smtp:Host", "smtp.example.com"),
        ("Web:BaseUrl", "https://portal.azmiu.edu.az"),
        ("AllowedHosts", "*"),
        ("Storage:Provider", "AzureBlob"),
        ("Storage:Blob:ServiceUri", "https://azmiustorage.blob.core.windows.net")
    };

    [Fact]
    public void Development_IsNeverBlocked() =>
        ProductionGuard.Validate(Config(), new FakeEnvironment(Environments.Development), HostRunMode.Normal);

    [Fact]
    public void CompleteProductionConfig_Passes() =>
        ProductionGuard.Validate(Config(Valid), new FakeEnvironment(Environments.Production), HostRunMode.Normal);

    [Fact]
    public void MissingSmtpAndHttpUrl_AreReportedTogether()
    {
        var config = Config(("Jwt:Key", "prod-key-0123456789-0123456789-0123456789"), ("Web:BaseUrl", "http://portal.azmiu.edu.az"), ("AllowedHosts", "*"));

        var error = Assert.Throws<InvalidOperationException>(() =>
            ProductionGuard.Validate(config, new FakeEnvironment(Environments.Production), HostRunMode.Normal));

        Assert.Contains("Email:Smtp:Host", error.Message);
        Assert.Contains("Web:BaseUrl", error.Message);
    }

    /// <summary>Produksiyada disk anbarı yalnız volume ilə və şüurlu icazə ilə qəbul olunur.</summary>
    [Fact]
    public void LocalStorageInProduction_IsRejectedWithoutVolume()
    {
        var withoutVolume = Config(Valid.Where(v => !v.Item1.StartsWith("Storage:"))
            .Append(("Storage:Provider", "Local"))
            .ToArray());

        var error = Assert.Throws<InvalidOperationException>(() =>
            ProductionGuard.Validate(withoutVolume, new FakeEnvironment(Environments.Production), HostRunMode.Normal));
        Assert.Contains("Storage:Provider=Local", error.Message);

        var dockerVolume = Config(Valid.Where(v => !v.Item1.StartsWith("Storage:"))
            .Append(("Storage:Provider", "Local"))
            .Append(("Storage:AllowLocalInProduction", "true"))
            .Append(("Storage:Local:Path", "/data/uploads"))
            .ToArray());

        ProductionGuard.Validate(dockerVolume, new FakeEnvironment(Environments.Production), HostRunMode.Normal);
    }

    [Fact]
    public void MigrateOnly_DoesNotNeedSmtp() =>
        ProductionGuard.Validate(
            Config(("Jwt:Key", "prod-key-0123456789-0123456789-0123456789")),
            new FakeEnvironment(Environments.Production),
            HostRunMode.MigrateOnly);

    [Fact]
    public void DevJwtKeyAndDemoData_AreRejectedInProduction()
    {
        var config = Config(Valid.Where(v => v.Item1 != "Jwt:Key")
            .Append(("Jwt:Key", "DEV-ONLY-azmiu-local-jwt-signing-key-do-not-use-in-prod"))
            .Append(("Seed:DemoData", "true"))
            .ToArray());

        var error = Assert.Throws<InvalidOperationException>(() =>
            ProductionGuard.Validate(config, new FakeEnvironment(Environments.Production), HostRunMode.Normal));

        Assert.Contains("Jwt:Key", error.Message);
        Assert.Contains("Seed:DemoData", error.Message);
    }

    [Fact]
    public void RunModeArguments_AreParsedAndStripped()
    {
        var args = new[] { "--urls", "http://+:8080", "--MIGRATE-ONLY" };

        Assert.Equal(HostRunMode.MigrateOnly, HostRunModeParser.Parse(args));
        Assert.Equal(HostRunMode.BootstrapAdmin, HostRunModeParser.Parse(new[] { "--bootstrap-admin" }));
        Assert.Equal(HostRunMode.Normal, HostRunModeParser.Parse(Array.Empty<string>()));
        Assert.Equal(new[] { "--urls", "http://+:8080" }, HostRunModeParser.StripModeArgs(args));
    }
}
