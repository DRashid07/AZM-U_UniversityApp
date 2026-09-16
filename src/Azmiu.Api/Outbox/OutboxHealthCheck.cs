using Azmiu.Api.Data;
using Azmiu.Api.Email;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

namespace Azmiu.Api.Outbox;

public class OutboxHealthCheck : IHealthCheck
{
    private const int StuckThreshold = 5;
    private static readonly TimeSpan StuckAfter = TimeSpan.FromMinutes(5);

    private readonly AppDbContext _db;
    private readonly EmailOptions _options;
    private readonly IHostEnvironment _environment;

    public OutboxHealthCheck(AppDbContext db, IOptions<EmailOptions> options, IHostEnvironment environment)
    {
        _db = db;
        _options = options.Value;
        _environment = environment;
    }

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        if (!_options.UseSmtp && !_environment.IsDevelopment())
            return HealthCheckResult.Unhealthy("SMTP konfiqurasiya olunmayıb — təsdiq məktubları göndərilmir.");

        try
        {
            var since = DateTime.UtcNow.AddDays(-1);
            var abandoned = await _db.OutboxMessages.CountAsync(m => m.Abandoned && m.CreatedAt >= since, cancellationToken);
            var stuckBefore = DateTime.UtcNow.Subtract(StuckAfter);
            var stuck = await _db.OutboxMessages.CountAsync(
                m => m.ProcessedAt == null && !m.Abandoned && m.CreatedAt < stuckBefore, cancellationToken);

            if (abandoned > 0)
                return HealthCheckResult.Degraded($"Son 24 saatda {abandoned} outbox işi dayandırıldı — SMTP və loglara baxın.");

            if (stuck >= StuckThreshold)
                return HealthCheckResult.Degraded($"{stuck} outbox işi 5 dəqiqədən çoxdur gözləyir — SMTP cavab vermir ola bilər.");

            return HealthCheckResult.Healthy(_options.UseSmtp ? "Məktub çatdırılması normaldır." : "SMTP yoxdur (development) — məktublar loga yazılır.");
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Degraded("Outbox yoxlanıla bilmədi.", ex);
        }
    }
}
