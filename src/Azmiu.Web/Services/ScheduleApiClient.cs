using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Azmiu.Shared.Dtos.Schedule;
using Azmiu.Shared.Enums;
using Azmiu.Web.Auth;

namespace Azmiu.Web.Services;

public class ScheduleApiClient : ApiClientBase
{
    public ScheduleApiClient(HttpClient http, BffTokenProvider tokens) : base(http, tokens)
    {
    }

    private static string DateQuery(DateOnly? date) =>
        date is { } d ? "?date=" + d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : string.Empty;

    public Task<WeekInfoDto?> GetWeekAsync(DateOnly? date = null, CancellationToken ct = default) =>
        GetOrDefaultAsync<WeekInfoDto>("api/schedule/week" + DateQuery(date), ct);

    public Task<GroupScheduleDto?> GetGroupScheduleAsync(int groupId, DateOnly? date = null, CancellationToken ct = default) =>
        GetOrDefaultAsync<GroupScheduleDto>($"api/schedule/groups/{groupId}" + DateQuery(date), ct);

    /// <summary>Müəllimin öz cədvəli (yalnız müəllim hesabı ilə).</summary>
    public Task<TeacherScheduleDto?> GetMyScheduleAsync(DateOnly? date = null, CancellationToken ct = default) =>
        GetOrDefaultAsync<TeacherScheduleDto>("api/schedule/mine" + DateQuery(date), ct);

    public Task<ApiResult<LessonDto>> CreateLessonAsync(LessonUpsertRequest request, CancellationToken ct = default) =>
        SendForResultAsync<LessonDto>(HttpMethod.Post, "api/schedule/lessons", request, ct);

    public Task<ApiResult<LessonDto>> UpdateLessonAsync(int id, LessonUpsertRequest request, CancellationToken ct = default) =>
        SendForResultAsync<LessonDto>(HttpMethod.Put, $"api/schedule/lessons/{id}", request, ct);

    public Task<ApiResult<bool>> DeleteLessonAsync(int id, CancellationToken ct = default) =>
        SendForResultAsync<bool>(HttpMethod.Delete, $"api/schedule/lessons/{id}", null, ct);

    /// <summary>Excel/CSV idxalı: <paramref name="apply"/> false — yalnız yoxlama.</summary>
    public async Task<ApiResult<ScheduleImportResultDto>> ImportAsync(Stream content, string fileName, ImportMode mode, bool apply, CancellationToken ct = default)
    {
        try
        {
            using var form = new MultipartFormDataContent();
            var file = new StreamContent(content);
            file.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
            form.Add(file, "file", fileName);
            form.Add(new StringContent(mode.ToString()), "mode");
            form.Add(new StringContent(apply ? "true" : "false"), "apply");

            using var response = await SendContentAsync(HttpMethod.Post, "api/schedule/import", form, ct);
            if (!response.IsSuccessStatusCode)
                return ApiResult<ScheduleImportResultDto>.Fail(await ApiErrorReader.ExtractAsync(response, ct));

            return ApiResult<ScheduleImportResultDto>.Ok((await response.Content.ReadFromJsonAsync<ScheduleImportResultDto>(ct))!);
        }
        catch (HttpRequestException)
        {
            return ApiResult<ScheduleImportResultDto>.Fail("Fayl serverə göndərilmədi. Bir az sonra yenidən cəhd edin.");
        }
    }

    public Task<ApiResult<CopyScheduleResultDto>> CopyAsync(CopyScheduleRequest request, CancellationToken ct = default) =>
        SendForResultAsync<CopyScheduleResultDto>(HttpMethod.Post, "api/schedule/copy", request, ct);

    /// <summary>Cədvəldə artıq olan otaq/müəllim toqquşmaları (admin).</summary>
    public async Task<List<ScheduleConflictDto>> GetConflictsAsync(CancellationToken ct = default) =>
        await GetOrDefaultAsync<List<ScheduleConflictDto>>("api/schedule/conflicts", ct) ?? new List<ScheduleConflictDto>();

    /// <summary>Qrupun təqvimi (.ics) — açıqdır, abunə ünvanı da budur.</summary>
    public Task<HttpResponseMessage> OpenGroupCalendarAsync(int groupId, CancellationToken ct = default) =>
        OpenStreamAsync($"api/schedule/groups/{groupId}/ical", ct);

    public Task<HttpResponseMessage> OpenMyCalendarAsync(CancellationToken ct = default) =>
        OpenStreamAsync("api/schedule/mine/ical", ct);

    public Task<HttpResponseMessage> OpenGroupPdfAsync(int groupId, string? week, CancellationToken ct = default) =>
        OpenStreamAsync($"api/schedule/groups/{groupId}/pdf" + WeekQuery(week), ct);

    public Task<HttpResponseMessage> OpenMyPdfAsync(string? week, CancellationToken ct = default) =>
        OpenStreamAsync("api/schedule/mine/pdf" + WeekQuery(week), ct);

    private static string WeekQuery(string? week) =>
        week is "ust" or "alt" ? "?week=" + week : string.Empty;

    /// <summary>İxrac faylı axınla — Web onu brauzerə ötürür.</summary>
    public Task<HttpResponseMessage> OpenExportAsync(int? groupId, bool csv, CancellationToken ct = default)
    {
        var query = new List<string>();
        if (groupId is { } id) query.Add($"groupId={id}");
        if (csv) query.Add("format=csv");
        return OpenStreamAsync("api/schedule/export" + (query.Count > 0 ? "?" + string.Join("&", query) : string.Empty), ct);
    }
}
