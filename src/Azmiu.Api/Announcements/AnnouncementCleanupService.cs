namespace Azmiu.Api.Announcements;

/// <summary>
/// Müddəti bitmiş tələbə elanlarını (məs. «itirilmiş əşya») bir aydan sonra şəkli ilə birlikdə silir: elan
/// lentlərdən müddət bitən kimi çıxır, müəllif bu ay ərzində onu uzada bilər. Rəsmi elanlara toxunulmur.
/// </summary>
public sealed class AnnouncementCleanupService : BackgroundService
{
    private readonly IServiceScopeFactory _scopes;
    private readonly IConfiguration _configuration;
    private readonly ILogger<AnnouncementCleanupService> _logger;

    public AnnouncementCleanupService(IServiceScopeFactory scopes, IConfiguration configuration, ILogger<AnnouncementCleanupService> logger)
    {
        _scopes = scopes;
        _configuration = configuration;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_configuration.GetValue("Announcements:Cleanup:Enabled", true))
            return;

        var interval = TimeSpan.FromMinutes(Math.Max(5, _configuration.GetValue("Announcements:Cleanup:IntervalMinutes", 360)));
        using var timer = new PeriodicTimer(interval);
        do
        {
            try
            {
                using var scope = _scopes.CreateScope();
                var removed = await scope.ServiceProvider.GetRequiredService<IAnnouncementService>().PurgeExpiredAsync(stoppingToken);
                if (removed > 0)
                    _logger.LogInformation("Müddəti bitmiş {Count} tələbə elanı silindi.", removed);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Köhnə elanların təmizlənməsi işləmədi.");
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
