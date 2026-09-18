using System.Net;
using Azmiu.Web.Services;
using Microsoft.Net.Http.Headers;

namespace Azmiu.Web.Endpoints;

/// <summary>
/// Bulud fayllarının endirilməsi. Brauzer birbaşa API-yə çıxa bilmir (API daxili ingress-dədir), ona görə
/// sorğu burada cookie ilə tanınır, API-yə isə sessiyanın access tokeni ilə ötürülür və cavab axınla verilir —
/// fayl Web-in yaddaşına yığılmır.
/// </summary>
public static class CloudEndpoints
{
    public static void MapCloudEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/cloud").RequireAuthorization();

        group.MapGet("/materials/{id:int}", async (int id, CloudApiClient cloud, HttpContext ctx, CancellationToken ct) =>
            await StreamAsync(ctx, await cloud.OpenMaterialAsync(id, ct), ct));

        group.MapGet("/submissions/{id:int}", async (int id, CloudApiClient cloud, HttpContext ctx, CancellationToken ct) =>
            await StreamAsync(ctx, await cloud.OpenSubmissionAsync(id, ct), ct));
    }

    internal static async Task<IResult> StreamAsync(HttpContext ctx, HttpResponseMessage response, CancellationToken ct)
    {
        using (response)
        {
            if (!response.IsSuccessStatusCode)
            {
                // İcazəsiz və ya olmayan fayl eyni cavabı alır: başqasının faylının varlığı bilinməsin.
                return response.StatusCode == HttpStatusCode.Forbidden
                    ? Results.Forbid()
                    : Results.NotFound();
            }

            var fileName = response.Content.Headers.ContentDisposition?.FileNameStar
                           ?? response.Content.Headers.ContentDisposition?.FileName?.Trim('"')
                           ?? "fayl";
            var contentType = response.Content.Headers.ContentType?.ToString() ?? "application/octet-stream";

            ctx.Response.StatusCode = StatusCodes.Status200OK;
            ctx.Response.ContentType = contentType;
            ctx.Response.Headers.XContentTypeOptions = "nosniff";
            ctx.Response.Headers.CacheControl = "private, no-store";
            ctx.Response.Headers.ContentDisposition =
                new ContentDispositionHeaderValue("attachment") { FileNameStar = fileName }.ToString();

            if (response.Content.Headers.ContentLength is { } length)
                ctx.Response.ContentLength = length;

            await using var stream = await response.Content.ReadAsStreamAsync(ct);
            await stream.CopyToAsync(ctx.Response.Body, ct);
            return Results.Empty;
        }
    }
}
