using System.Collections.Concurrent;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Azmiu.Api.Auth;
using Azmiu.Api.Data;
using Azmiu.Api.Email;
using Azmiu.Api.Entities;
using Azmiu.Shared.Dtos.Auth;
using Azmiu.Shared.Enums;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Azmiu.Tests;

public record CapturedEmail(string To, string Subject, string Body);

public class TestEmailSender : IEmailSender
{
    public ConcurrentQueue<CapturedEmail> Sent { get; } = new();

    public Task SendAsync(string toEmail, string subject, string htmlBody, CancellationToken ct = default)
    {
        Sent.Enqueue(new CapturedEmail(toEmail, subject, htmlBody));
        return Task.CompletedTask;
    }

    /// <summary>Məktublar outbox-dan arxa planda gedir — gələnə qədər qısa müddət gözlənilir.</summary>
    public async Task<CapturedEmail?> WaitForAsync(string to, string subjectPart, TimeSpan? timeout = null)
    {
        var deadline = DateTime.UtcNow + (timeout ?? TimeSpan.FromSeconds(15));
        while (DateTime.UtcNow < deadline)
        {
            var match = Sent.LastOrDefault(e =>
                e.To.Equals(to, StringComparison.OrdinalIgnoreCase) &&
                e.Subject.Contains(subjectPart, StringComparison.OrdinalIgnoreCase));
            if (match is not null)
                return match;
            await Task.Delay(100);
        }
        return null;
    }
}

/// <summary>
/// API-ni development rejimində, hər test sinfi üçün ayrıca SQLite faylı ilə qaldırır (demo məlumatlarla).
/// Məktublar tutulur, rate limitlər söndürülür.
/// </summary>
public class ApiFactory : WebApplicationFactory<Program>
{
    public const string AdminEmail = "admin@test.azmiu";
    public const string AdminPassword = "Admin12345";
    public const string DefaultPassword = "Passw0rd1";

    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"azmiu-test-{Guid.NewGuid():N}.db");

    /// <summary>Bulud faylları test qovluğuna yazılır — layihənin öz uploads qovluğuna toxunulmur.</summary>
    private readonly string _storagePath = Path.Combine(Path.GetTempPath(), $"azmiu-test-files-{Guid.NewGuid():N}");

    public TestEmailSender Emails { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:DefaultConnection", $"Data Source={_dbPath}");
        builder.UseSetting("Database:Provider", "Sqlite");
        builder.UseSetting("Database:MigrateOnStartup", "true");
        builder.UseSetting("Jwt:Key", "Test-mühiti-üçün-64-simvolluq-imza-açarı-0123456789-ABCDEFGHIJKLMN");
        builder.UseSetting("SeedAdmin:Email", AdminEmail);
        builder.UseSetting("SeedAdmin:Password", AdminPassword);
        builder.UseSetting("Seed:DemoData", "true");
        builder.UseSetting("Storage:Provider", "Local");
        builder.UseSetting("Storage:Local:Path", _storagePath);
        builder.UseSetting("RateLimiting:Auth:PermitLimit", "1000000");
        builder.UseSetting("RateLimiting:Social:PermitLimit", "1000000");
        builder.UseSetting("RateLimiting:Contact:PermitLimit", "1000000");

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IEmailSender>();
            services.AddSingleton<IEmailSender>(Emails);
        });
    }

    /// <summary>E-poçtu təsdiqlənmiş tələbə hesabı birbaşa yaradılır (qeydiyyat axını ayrıca yoxlanılır).</summary>
    public Task<string> CreateStudentAsync(string? password = null) => CreateStudentAsync(null, password);

    public async Task<string> CreateStudentAsync(int? groupId, string? password = null, AccountApproval approval = AccountApproval.Approved)
    {
        var email = $"student_{Guid.NewGuid():N}@test.azmiu";
        using var scope = Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            FullName = "Test Tələbə",
            GroupId = groupId,
            Approval = approval,
            CreatedAt = DateTime.UtcNow
        };

        var created = await users.CreateAsync(user, password ?? DefaultPassword);
        Assert.True(created.Succeeded, string.Join("; ", created.Errors.Select(e => e.Description)));
        await users.AddToRoleAsync(user, Roles.Student);
        return email;
    }

    /// <summary>Müəllim hesabı (real axında bunu admin yaradır və şifrəni müəllim özü təyin edir).</summary>
    public async Task<string> CreateTeacherAsync(string? password = null)
    {
        var email = $"teacher_{Guid.NewGuid():N}@test.azmiu";
        using var scope = Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            FullName = "Test Müəllim",
            CreatedAt = DateTime.UtcNow
        };

        var created = await users.CreateAsync(user, password ?? DefaultPassword);
        Assert.True(created.Succeeded, string.Join("; ", created.Errors.Select(e => e.Description)));
        await users.AddToRoleAsync(user, Roles.Teacher);
        return email;
    }

    public async Task<Guid> UserIdAsync(string email)
    {
        using var scope = Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        return (await users.FindByEmailAsync(email))!.Id;
    }

    /// <summary>Məktubdakı portal linki (düymənin href-i) — məs. <c>/confirm-email-change?…</c>.</summary>
    public static string LinkFrom(CapturedEmail email, string path)
    {
        var match = System.Text.RegularExpressions.Regex.Match(email.Body, "href=\"(?<url>[^\"]*" + System.Text.RegularExpressions.Regex.Escape(path) + "[^\"]*)\"");
        Assert.True(match.Success, $"Məktubda {path} linki yoxdur.");
        return System.Net.WebUtility.HtmlDecode(match.Groups["url"].Value);
    }

    /// <summary>Testlər üçün bazaya birbaşa müraciət (məs. son tarixi keçmişə çəkmək).</summary>
    public async Task WithDbAsync(Func<AppDbContext, Task> action)
    {
        using var scope = Services.CreateScope();
        await action(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    public async Task<AuthResponse> LoginAsync(HttpClient client, string email, string? password = null)
    {
        using var response = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest { Email = email, Password = password ?? DefaultPassword });
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<AuthResponse>())!;
    }

    public HttpClient CreateClient(string accessToken)
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        return client;
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (!disposing)
            return;

        SqliteConnection.ClearAllPools();
        foreach (var file in new[] { _dbPath, _dbPath + "-shm", _dbPath + "-wal" })
        {
            try { File.Delete(file); } catch (IOException) { }
        }

        try { Directory.Delete(_storagePath, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }
}
