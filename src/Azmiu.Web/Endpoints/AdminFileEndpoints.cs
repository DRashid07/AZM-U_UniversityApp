using Azmiu.Web.Services;

namespace Azmiu.Web.Endpoints;

/// <summary>
/// Admin fayl yükləmələri (cədvəlin Excel/CSV ixracı). Yol <c>/admin</c> altındadır — admin olmayan onu da
/// panel kimi 404 kimi görür; API-yə sessiyanın tokeni ilə gedilir və fayl axınla ötürülür.
/// </summary>
public static class AdminFileEndpoints
{
    public static void MapAdminFileEndpoints(this WebApplication app)
    {
        app.MapGet("/admin/export/schedule", async (int? groupId, string? format, ScheduleApiClient schedule, HttpContext ctx, CancellationToken ct) =>
                await CloudEndpoints.StreamAsync(ctx,
                    await schedule.OpenExportAsync(groupId, string.Equals(format, "csv", StringComparison.OrdinalIgnoreCase), ct), ct))
            .RequireAuthorization(policy => policy.RequireRole("Admin"));
    }
}
