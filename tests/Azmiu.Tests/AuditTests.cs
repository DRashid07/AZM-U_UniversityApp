using System.Net;
using System.Net.Http.Json;
using Azmiu.Shared.Dtos;
using Azmiu.Shared.Dtos.Academic;
using Azmiu.Shared.Dtos.Admin;

namespace Azmiu.Tests;

public class AuditTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory;

    public AuditTests(ApiFactory factory) => _factory = factory;

    private async Task<HttpClient> AdminClientAsync()
    {
        var admin = await _factory.LoginAsync(_factory.CreateClient(), ApiFactory.AdminEmail, ApiFactory.AdminPassword);
        return _factory.CreateClient(admin.AccessToken);
    }

    [Fact]
    public async Task FacultyCreateAndDelete_AreRecordedWithActorAndDetails()
    {
        using var admin = await AdminClientAsync();
        // Proxy arxasında real IP yalnız bu başlıqda gəlir (TestServer-in öz bağlantısında IP yoxdur).
        admin.DefaultRequestHeaders.Add("X-Forwarded-For", "203.0.113.9, 10.0.0.1");
        var name = "Audit fakültəsi " + Guid.NewGuid().ToString("N")[..6];

        using var created = await admin.PostAsJsonAsync("/api/academic/faculties", new CreateFacultyRequest { Name = name });
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        var faculty = (await created.Content.ReadFromJsonAsync<FacultyDto>())!;

        using var deleted = await admin.DeleteAsync($"/api/academic/faculties/{faculty.Id}");
        Assert.Equal(HttpStatusCode.OK, deleted.StatusCode);

        var log = await admin.GetFromJsonAsync<PagedResult<AuditLogDto>>("/api/admin/audit?pageSize=50");

        var create = log!.Items.Single(a => a.Action == AuditActions.FacultyCreated && a.Details == name);
        Assert.Equal(ApiFactory.AdminEmail, create.ActorName, ignoreCase: true);
        Assert.Equal("Admin", create.ActorRole);
        Assert.Equal("Faculty", create.EntityType);
        Assert.Equal(faculty.Id.ToString(), create.EntityId);
        Assert.Equal("203.0.113.9", create.IpAddress);

        Assert.Contains(log.Items, a => a.Action == AuditActions.FacultyDeleted && a.Details == name);
    }

    /// <summary>Jurnal ən yeni qeydi əvvəldə verir və əməliyyat koduna görə süzülür.</summary>
    [Fact]
    public async Task Query_FiltersByActionAndOrdersNewestFirst()
    {
        using var admin = await AdminClientAsync();
        var faculties = await admin.GetFromJsonAsync<List<FacultyDto>>("/api/academic/faculties");
        var facultyId = faculties!.First().Id;

        var firstCode = "AUD-" + Random.Shared.Next(1000, 9999);
        var secondCode = "AUD-" + Random.Shared.Next(1000, 9999);
        foreach (var code in new[] { firstCode, secondCode })
        {
            using var response = await admin.PostAsJsonAsync("/api/academic/groups",
                new CreateGroupRequest { Code = code, Course = 1, FacultyId = facultyId });
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        var filtered = await admin.GetFromJsonAsync<PagedResult<AuditLogDto>>(
            $"/api/admin/audit?action={AuditActions.GroupCreated}");

        Assert.NotEmpty(filtered!.Items);
        Assert.All(filtered.Items, item => Assert.Equal(AuditActions.GroupCreated, item.Action));
        Assert.Contains(secondCode, filtered.Items[0].Details);
    }

    [Fact]
    public async Task Audit_IsNotReadableByStudentsOrAnonymous()
    {
        var email = await _factory.CreateStudentAsync();
        var student = await _factory.LoginAsync(_factory.CreateClient(), email);

        using var studentClient = _factory.CreateClient(student.AccessToken);
        using var forbidden = await studentClient.GetAsync("/api/admin/audit");
        using var anonymous = await _factory.CreateClient().GetAsync("/api/admin/audit");

        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
    }

    /// <summary>Qeydiyyat outbox işçisində tamamlanır — orada sorğu konteksti yoxdur, aktyor açıq ötürülür.</summary>
    [Fact]
    public async Task Registration_IsRecordedEvenWithoutRequestContext()
    {
        var client = _factory.CreateClient();
        var faculties = await client.GetFromJsonAsync<List<FacultyDto>>("/api/academic/faculties");
        var groupId = faculties!.SelectMany(f => f.Groups).First().Id;
        var email = $"audit_{Guid.NewGuid():N}@test.azmiu";

        using var register = await client.PostAsJsonAsync("/api/auth/register", new
        {
            fullName = "Audit Tələbə",
            email,
            groupId,
            password = ApiFactory.DefaultPassword,
            confirmPassword = ApiFactory.DefaultPassword,
            formLoadedAt = DateTimeOffset.UtcNow.AddSeconds(-10).ToUnixTimeMilliseconds()
        });
        Assert.Equal(HttpStatusCode.OK, register.StatusCode);

        // Hesab arxa planda yaradılır: təsdiq məktubu gələndə audit qeydi də yazılmış olur.
        Assert.NotNull(await _factory.Emails.WaitForAsync(email, "təsdiq"));

        using var admin = await AdminClientAsync();
        var log = await admin.GetFromJsonAsync<PagedResult<AuditLogDto>>(
            $"/api/admin/audit?action={AuditActions.UserRegistered}&pageSize=100");

        var entry = log!.Items.Single(a => string.Equals(a.Details, email, StringComparison.OrdinalIgnoreCase));
        Assert.Equal(email, entry.ActorName, ignoreCase: true);
        Assert.Equal("User", entry.EntityType);
    }
}
