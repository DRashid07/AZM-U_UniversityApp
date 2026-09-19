using System.Net;
using System.Text.RegularExpressions;
using Azmiu.Web.Services;
using Microsoft.Net.Http.Headers;

namespace Azmiu.Web.Endpoints;

/// <summary>
/// API-dən gələn açıq fayllar: cədvəlin təqvimi (.ics) və PDF-i, elan şəkilləri. API daxili ingress-dədir —
/// Web onları cookie-dəki sessiya ilə (varsa) istəyir və cavabı axınla ötürür.
/// </summary>
public static partial class PublicFileEndpoints
{
    public static void MapPublicFileEndpoints(this WebApplication app)
    {
        // Qrup cədvəli açıqdır: bu ünvan Google/Apple təqviminə abunə kimi də verilir (webcal://…) və təqvim onu
        // vaxtaşırı yenidən yükləyir — cədvəl dəyişəndə telefondakı dərslər də yenilənir.
        app.MapGet("/calendar/groups/{groupId:int}.ics", async (int groupId, ScheduleApiClient schedule, HttpContext ctx, CancellationToken ct) =>
            await ProxyAsync(ctx, await schedule.OpenGroupCalendarAsync(groupId, ct), inline: true, "public, max-age=900", ct));

        app.MapGet("/calendar/mine.ics", async (ScheduleApiClient schedule, HttpContext ctx, CancellationToken ct) =>
                await ProxyAsync(ctx, await schedule.OpenMyCalendarAsync(ct), inline: false, "private, no-store", ct))
            .RequireAuthorization(policy => policy.RequireRole("Teacher"));

        app.MapGet("/schedule/pdf/{groupId:int}", async (int groupId, string? week, ScheduleApiClient schedule, HttpContext ctx, CancellationToken ct) =>
            await ProxyAsync(ctx, await schedule.OpenGroupPdfAsync(groupId, week, ct), inline: false, "public, max-age=300", ct));

        app.MapGet("/schedule/pdf/mine", async (string? week, ScheduleApiClient schedule, HttpContext ctx, CancellationToken ct) =>
                await ProxyAsync(ctx, await schedule.OpenMyPdfAsync(week, ct), inline: false, "private, no-store", ct))
            .RequireAuthorization(policy => policy.RequireRole("Teacher"));

        // Elan şəkli: keş başlığını API qoyur — açıq elanınkı keşlənir, müddəti bitmişinki (yalnız müəllif görür) yox.
        app.MapGet("/media/announcements/{id:int}", async (int id, AnnouncementApiClient announcements, HttpContext ctx, CancellationToken ct) =>
            await ProxyAsync(ctx, await announcements.OpenImageAsync(id, ct), inline: true, cacheControl: null, ct));
    }

    private static async Task<IResult> ProxyAsync(HttpContext ctx, HttpResponseMessage response, bool inline, string? cacheControl, CancellationToken ct)
    {
        using (response)
        {
            if (!response.IsSuccessStatusCode)
                return response.StatusCode == HttpStatusCode.Forbidden ? Results.Forbid() : Results.NotFound();

            var contentType = response.Content.Headers.ContentType?.ToString() ?? "application/octet-stream";
            ctx.Response.StatusCode = StatusCodes.Status200OK;
            ctx.Response.ContentType = contentType;
            ctx.Response.Headers.XContentTypeOptions = "nosniff";
            ctx.Response.Headers.CacheControl = cacheControl ?? response.Headers.CacheControl?.ToString() ?? "private, no-store";

            var fileName = response.Content.Headers.ContentDisposition?.FileNameStar
                           ?? response.Content.Headers.ContentDisposition?.FileName?.Trim('"');
            if (fileName is not null && SafeName().IsMatch(fileName))
            {
                ctx.Response.Headers.ContentDisposition =
                    new ContentDispositionHeaderValue(inline ? "inline" : "attachment") { FileNameStar = fileName }.ToString();
            }

            if (response.Content.Headers.ContentLength is { } length)
                ctx.Response.ContentLength = length;

            await using var stream = await response.Content.ReadAsStreamAsync(ct);
            await stream.CopyToAsync(ctx.Response.Body, ct);
            return Results.Empty;
        }
    }

    /// <summary>API-nin verdiyi ad yalnız ASCII hərf, rəqəm, «-» və nöqtədən ibarət olmalıdır.</summary>
    [GeneratedRegex(@"^[A-Za-z0-9._-]{1,120}$")]
    private static partial Regex SafeName();
}
