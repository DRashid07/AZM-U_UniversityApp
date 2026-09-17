using Azmiu.Api.Academic;
using Azmiu.Api.Auth;
using Azmiu.Api.Common;
using Azmiu.Api.Hosting;
using Azmiu.Api.Schedule;
using Azmiu.Shared.Academic;
using Azmiu.Shared.Dtos.Schedule;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OutputCaching;

namespace Azmiu.Api.Controllers;

[ApiController]
[Route("api/schedule")]
public class ScheduleController : ControllerBase
{
    private readonly IScheduleService _schedule;
    private readonly ISemesterService _semester;
    private readonly IOutputCacheStore _cache;

    public ScheduleController(IScheduleService schedule, ISemesterService semester, IOutputCacheStore cache)
    {
        _schedule = schedule;
        _semester = semester;
        _cache = cache;
    }

    /// <summary>Verilən tarixin (default: bu gün, Bakı vaxtı) üst və ya alt həftə olduğunu qaytarır.</summary>
    [OutputCache(PolicyName = OutputCachePolicies.Schedule)]
    [HttpGet("week")]
    public async Task<ActionResult<WeekInfoDto>> GetWeek([FromQuery] DateOnly? date, CancellationToken ct) =>
        Ok(await _semester.GetWeekInfoAsync(date ?? AzClock.Today, ct));

    [OutputCache(PolicyName = OutputCachePolicies.Schedule)]
    [HttpGet("groups/{groupId:int}")]
    public async Task<ActionResult> GetGroupSchedule(int groupId, [FromQuery] DateOnly? date, CancellationToken ct) =>
        (await _schedule.GetGroupScheduleAsync(groupId, date ?? AzClock.Today, ct)).ToActionResult(this);

    [Authorize(Roles = Roles.Admin)]
    [HttpPost("lessons")]
    public async Task<ActionResult> CreateLesson(LessonUpsertRequest request, CancellationToken ct) =>
        await EvictAfterAsync(await _schedule.CreateLessonAsync(request, ct), ct);

    [Authorize(Roles = Roles.Admin)]
    [HttpPut("lessons/{id:int}")]
    public async Task<ActionResult> UpdateLesson(int id, LessonUpsertRequest request, CancellationToken ct) =>
        await EvictAfterAsync(await _schedule.UpdateLessonAsync(id, request, ct), ct);

    [Authorize(Roles = Roles.Admin)]
    [HttpDelete("lessons/{id:int}")]
    public async Task<ActionResult> DeleteLesson(int id, CancellationToken ct) =>
        await EvictAfterAsync(await _schedule.DeleteLessonAsync(id, ct), ct);

    private async Task<ActionResult> EvictAfterAsync<T>(ServiceResult<T> result, CancellationToken ct)
    {
        await _cache.EvictByTagAsync(OutputCachePolicies.Schedule, ct);
        return result.ToActionResult(this);
    }
}
