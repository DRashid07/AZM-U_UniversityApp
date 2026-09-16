using System.Globalization;
using Azmiu.Shared.Dtos.Schedule;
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

    public Task<ApiResult<LessonDto>> CreateLessonAsync(LessonUpsertRequest request, CancellationToken ct = default) =>
        SendForResultAsync<LessonDto>(HttpMethod.Post, "api/schedule/lessons", request, ct);

    public Task<ApiResult<LessonDto>> UpdateLessonAsync(int id, LessonUpsertRequest request, CancellationToken ct = default) =>
        SendForResultAsync<LessonDto>(HttpMethod.Put, $"api/schedule/lessons/{id}", request, ct);

    public Task<ApiResult<bool>> DeleteLessonAsync(int id, CancellationToken ct = default) =>
        SendForResultAsync<bool>(HttpMethod.Delete, $"api/schedule/lessons/{id}", null, ct);
}
