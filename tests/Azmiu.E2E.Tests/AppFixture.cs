using System.Diagnostics;
using System.Net.Http.Json;
using System.Text;
using Microsoft.Data.Sqlite;
using Microsoft.Playwright;

namespace Azmiu.E2E.Tests;

/// <summary>
/// V7-dəki AppFixture-in AZMİU versiyası: API və Web ayrıca proses kimi, hər qaçış üçün təzə SQLite bazası ilə
/// qalxır (Docker/PostgreSQL lazım deyil). Tətbiqlər test layihəsi ilə birlikdə yığılır.
/// </summary>
public class AppFixture : IAsyncLifetime
{
    public const string ApiUrl = "http://127.0.0.1:5396";
    public const string BaseUrl = "http://127.0.0.1:5397";

    public const string AdminEmail = "admin@azmiu.edu.az";
    public const string AdminPassword = "Admin12345";
    public const string StudentEmail = "telebe@azmiu.edu.az";
    public const string StudentPassword = "Telebe12345";
    public const string TeacherEmail = "muellim@azmiu.edu.az";
    public const string TeacherPassword = "Muellim12345";

    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"azmiu-e2e-{Guid.NewGuid():N}.db");
    private readonly StringBuilder _logs = new();
    private Process? _api;
    private Process? _web;
    private IPlaywright? _playwright;

    public IBrowser Browser { get; private set; } = null!;

    private string ConnectionString => $"Data Source={_dbPath}";

    public async Task InitializeAsync()
    {
        var root = FindRepoRoot();

        _api = StartApp("Azmiu.Api", root, new Dictionary<string, string>
        {
            ["ASPNETCORE_ENVIRONMENT"] = "Development",
            ["ASPNETCORE_URLS"] = ApiUrl,
            ["ConnectionStrings__DefaultConnection"] = ConnectionString,
            ["Database__Provider"] = "Sqlite",
            ["Web__BaseUrl"] = BaseUrl,
            ["RateLimiting__Auth__PermitLimit"] = "1000000",
            ["RateLimiting__Social__PermitLimit"] = "1000000",
            ["RateLimiting__Contact__PermitLimit"] = "1000000"
        });
        await WaitForReadyAsync($"{ApiUrl}/health/ready", TimeSpan.FromSeconds(90));

        _web = StartApp("Azmiu.Web", root, new Dictionary<string, string>
        {
            ["ASPNETCORE_ENVIRONMENT"] = "Development",
            ["ASPNETCORE_URLS"] = BaseUrl,
            ["ApiBaseUrl"] = ApiUrl,
            ["RateLimiting__sign-in__PermitLimit"] = "1000000",
            ["RateLimiting__sign-up__PermitLimit"] = "1000000",
            ["RateLimiting__contact__PermitLimit"] = "1000000"
        });
        await WaitForReadyAsync($"{BaseUrl}/health/ready", TimeSpan.FromSeconds(90));

        _playwright = await Playwright.CreateAsync();
        Browser = await _playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions { Headless = true });
        Assertions.SetDefaultExpectTimeout(15000);
    }

    public async Task DisposeAsync()
    {
        if (Browser is not null)
            await Browser.CloseAsync();
        _playwright?.Dispose();

        KillProcess(_web);
        KillProcess(_api);

        SqliteConnection.ClearAllPools();
        foreach (var file in new[] { _dbPath, _dbPath + "-shm", _dbPath + "-wal" })
        {
            try { File.Delete(file); } catch (IOException) { }
        }
    }

    public async Task<IPage> NewPageAsync()
    {
        var context = await Browser.NewContextAsync(new BrowserNewContextOptions { BaseURL = BaseUrl });
        var page = await context.NewPageAsync();
        // Sayt xarici mənbə yükləmir (ikonlar və şriftlər öz serverindədir) — belə sorğu olarsa, test bunu görsün.
        await page.RouteAsync(url => !url.StartsWith(BaseUrl, StringComparison.Ordinal), route => route.AbortAsync());
        return page;
    }

    public HttpClient CreateApiClient() => new() { BaseAddress = new Uri(ApiUrl + "/") };

    /// <summary>
    /// Qeydiyyat API ilə, e-poçtun təsdiqi isə birbaşa bazada (məktub axını inteqrasiya testlərində yoxlanılır).
    /// Universitet e-poçtu (@azmiu.edu.az) ilə hesab dərhal təsdiqlənir, başqa ünvanla isə admin təsdiqini gözləyir.
    /// </summary>
    public async Task<string> RegisterConfirmedStudentAsync(string password, bool universityEmail = false)
    {
        using var api = CreateApiClient();
        var faculties = await api.GetFromJsonAsync<List<FacultyItem>>("api/academic/faculties");
        var groupId = faculties!.SelectMany(f => f.Groups).First().Id;

        var email = $"e2e_{Guid.NewGuid():N}@{(universityEmail ? "azmiu.edu.az" : "e2e.azmiu")}";
        using var register = await api.PostAsJsonAsync("api/auth/register", new
        {
            fullName = "Sınaq Tələbə",
            email,
            groupId,
            password,
            confirmPassword = password,
            formLoadedAt = DateTimeOffset.UtcNow.AddSeconds(-10).ToUnixTimeMilliseconds()
        });
        register.EnsureSuccessStatusCode();

        // Hesab outbox-da yaradılır — sətir görünənə qədər gözlənilir.
        var deadline = DateTime.UtcNow.AddSeconds(30);
        while (DateTime.UtcNow < deadline)
        {
            await using var connection = new SqliteConnection(ConnectionString);
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = "UPDATE AspNetUsers SET EmailConfirmed = 1 WHERE NormalizedEmail = upper($email)";
            command.Parameters.AddWithValue("$email", email);
            if (await command.ExecuteNonQueryAsync() == 1)
                return email;
            await Task.Delay(250);
        }

        throw new TimeoutException($"Qeydiyyat outbox-da tamamlanmadı: {email}{Environment.NewLine}{Logs}");
    }

    /// <summary>Tələbənin qrupunu bazada boşaldır — admin qrupu silmiş kimi (GroupId → NULL, cookie isə köhnə qalır).</summary>
    public async Task ClearStudentGroupAsync(string email)
    {
        await using var connection = new SqliteConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "UPDATE AspNetUsers SET GroupId = NULL WHERE NormalizedEmail = upper($email)";
        command.Parameters.AddWithValue("$email", email);
        Assert.Equal(1, await command.ExecuteNonQueryAsync());
    }

    public string Logs
    {
        get { lock (_logs) return _logs.ToString(); }
    }

    private sealed record FacultyItem(int Id, List<GroupItem> Groups);

    private sealed record GroupItem(int Id);

    private Process StartApp(string project, string root, Dictionary<string, string> environment)
    {
        var dll = FindAppDll(project, root);
        var info = new ProcessStartInfo("dotnet")
        {
            // Development appsettings və statik fayllar layihə qovluğundan oxunur.
            WorkingDirectory = Path.Combine(root, "src", project),
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        info.ArgumentList.Add(dll);
        foreach (var (key, value) in environment)
            info.Environment[key] = value;

        var process = Process.Start(info)!;
        process.OutputDataReceived += (_, e) => Append(project, e.Data);
        process.ErrorDataReceived += (_, e) => Append(project, e.Data);
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        return process;
    }

    private void Append(string source, string? line)
    {
        if (line is null)
            return;
        lock (_logs)
            _logs.Append('[').Append(source).Append("] ").AppendLine(line);
    }

    /// <summary>
    /// Adi yığımda (bin/Debug) və --artifacts-path ilə yığımda (artifacts/bin/Layihə/debug) işləyir.
    /// AZMIU_E2E_BIN_ROOT ilə başqa yer göstərmək olar.
    /// </summary>
    private static string FindAppDll(string project, string root)
    {
        var candidates = new List<string>();
        var binRoot = Environment.GetEnvironmentVariable("AZMIU_E2E_BIN_ROOT");
        if (!string.IsNullOrWhiteSpace(binRoot))
            candidates.Add(Path.Combine(binRoot, project, "debug", project + ".dll"));

        // Test assembly-si: artifacts/bin/Azmiu.E2E.Tests/debug → artifacts/bin/<project>/debug
        var testBin = new DirectoryInfo(AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar));
        if (testBin.Parent?.Parent is { } artifactsBin)
            candidates.Add(Path.Combine(artifactsBin.FullName, project, testBin.Name, project + ".dll"));

        var configuration = AppContext.BaseDirectory.Contains($"{Path.DirectorySeparatorChar}Release{Path.DirectorySeparatorChar}") ? "Release" : "Debug";
        candidates.Add(Path.Combine(root, "src", project, "bin", configuration, "net10.0", project + ".dll"));

        return candidates.FirstOrDefault(File.Exists)
            ?? throw new FileNotFoundException($"{project}.dll tapılmadı (əvvəlcə solution-u yığın). Yoxlanılan yerlər:{Environment.NewLine}{string.Join(Environment.NewLine, candidates)}");
    }

    private async Task WaitForReadyAsync(string url, TimeSpan timeout)
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
        var stopwatch = Stopwatch.StartNew();
        while (stopwatch.Elapsed < timeout)
        {
            try
            {
                using var response = await http.GetAsync(url);
                if (response.IsSuccessStatusCode)
                    return;
            }
            catch (HttpRequestException)
            {
            }
            catch (TaskCanceledException)
            {
            }

            if (_api is { HasExited: true } || _web is { HasExited: true })
                break;
            await Task.Delay(500);
        }

        throw new TimeoutException($"Tətbiq vaxtında hazır olmadı: {url}{Environment.NewLine}{Logs}");
    }

    private static void KillProcess(Process? process)
    {
        try
        {
            if (process is { HasExited: false })
                process.Kill(entireProcessTree: true);
        }
        catch (InvalidOperationException)
        {
        }
    }

    private static string FindRepoRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Azmiu.slnx")))
            directory = directory.Parent;

        // --artifacts-path repo-dan kənarda ola bilər — onda test mənbə faylının yeri istifadə olunur.
        return directory?.FullName ?? RepoRootFromSource();
    }

    private static string RepoRootFromSource([System.Runtime.CompilerServices.CallerFilePath] string path = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(path)!, "..", ".."));
}

[CollectionDefinition("e2e")]
public class E2ECollection : ICollectionFixture<AppFixture>
{
}
