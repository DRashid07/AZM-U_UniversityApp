using Azmiu.Api.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Azmiu.Api.Hosting;

public static class HealthTags
{
    /// <summary>Hər 30 saniyədən bir: yalnız baza. Uğursuz olsa, replika trafikdən çıxarılır.</summary>
    public const string Ready = "ready";

    /// <summary>Yalnız başlanğıcda: miqrasiyalar və məktub növbəsi də yoxlanılır.</summary>
    public const string Startup = "startup";
}

/// <summary>
/// Miqrasiya startda işləmirsə (produksiya), yeni image köhnə sxemlə qalxmasın: startup probe keçmir və
/// Container Apps trafiki köhnə revision-da saxlayır. Deploy skripti bunu açıq xəta kimi göstərir.
/// </summary>
public class PendingMigrationsHealthCheck : IHealthCheck
{
    private readonly AppDbContext _db;

    public PendingMigrationsHealthCheck(AppDbContext db) => _db = db;

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken ct = default)
    {
        // SQLite miqrasiyalarla deyil, EnsureCreated ilə qurulur (yalnız development).
        if (!_db.Database.IsNpgsql())
            return HealthCheckResult.Healthy();

        var pending = (await _db.Database.GetPendingMigrationsAsync(ct)).Count();
        return pending == 0
            ? HealthCheckResult.Healthy()
            : HealthCheckResult.Unhealthy($"{pending} miqrasiya gözləyir — əvvəlcə migrate job (--migrate-only) işlədilməlidir.");
    }
}
