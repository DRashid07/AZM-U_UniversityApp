using System.Diagnostics;

namespace Azmiu.Web.Hosting;

/// <summary>
/// Container Apps-də Web və API sorğu olmayanda sıfıra enir (minReplicas=0) və ilk sorğuda ~20 s-də qalxır. Əvvəl bu ardıcıl
/// gedirdi: Web qalxır, ilk səhifə API-ni çağırır, API də yalnız onda qalxmağa başlayır — istifadəçi ~40–50 s gözləyirdi və
/// zəif internetdə brauzer çox vaxt bundan əvvəl təslim olurdu. Web qalxan kimi API-yə bir sorğu göndərilir: iki soyuq açılış
/// üst-üstə düşür. Alınmasa heç nəyə mane olmur — səhifələr API-ni onsuz da özləri çağırır.
/// </summary>
public sealed class ApiWarmup : BackgroundService
{
    public const string ClientName = "api-warmup";

    private readonly IHttpClientFactory _factory;
    private readonly IConfiguration _configuration;
    private readonly ILogger<ApiWarmup> _logger;

    public ApiWarmup(IHttpClientFactory factory, IConfiguration configuration, ILogger<ApiWarmup> logger)
    {
        _factory = factory;
        _configuration = configuration;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!(_configuration.GetValue<bool?>("ApiWarmup:Enabled") ?? true))
            return;

        var client = _factory.CreateClient(ClientName);
        var watch = Stopwatch.StartNew();

        for (var attempt = 1; attempt <= 3; attempt++)
        {
            try
            {
                using var response = await client.GetAsync("health/live", stoppingToken);
                if (response.IsSuccessStatusCode)
                {
                    _logger.LogInformation("API oyandı: {Seconds:0.0} s", watch.Elapsed.TotalSeconds);
                    return;
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
            {
                _logger.LogDebug(ex, "API oyatma cəhdi {Attempt} alınmadı", attempt);
            }

            if (attempt < 3)
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
        }
    }
}
