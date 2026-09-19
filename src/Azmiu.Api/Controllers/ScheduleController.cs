using System.Security.Claims;
using Azmiu.Api.Academic;
using Azmiu.Api.Auth;
using Azmiu.Api.Common;
using Azmiu.Api.Hosting;
using Azmiu.Api.Schedule;
using Azmiu.Shared.Academic;
using Azmiu.Shared.Dtos.Schedule;
using Azmiu.Shared.Enums;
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

    /// <summary>Müəllimin bütün qruplardakı dərsləri — şəxsi olduğu üçün keşlənmir.</summary>
    [Authorize(Roles = Roles.Teacher)]
    [HttpGet("mine")]
    public async Task<ActionResult> GetMySchedule([FromQuery] DateOnly? date, CancellationToken ct)
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var teacherId))
            return Unauthorized();

        return (await _schedule.GetTeacherScheduleAsync(teacherId, date ?? AzClock.Today, ct)).ToActionResult(this);
    }

    /// <summary>
    /// Excel (.xlsx) və ya CSV faylından toplu idxal. <c>apply=false</c> — yalnız yoxlama; xəta varsa heç nə yazılmır.
    /// </summary>
    [Authorize(Roles = Roles.Admin)]
    [RequestSizeLimit(ScheduleTransferService.MaxFileBytes + 64 * 1024)]
    [HttpPost("import")]
    public async Task<ActionResult<ScheduleImportResultDto>> Import(
        [FromForm] IFormFile? file,
        [FromForm] ImportMode mode,
        [FromForm] bool apply,
        [FromServices] IScheduleTransferService transfer,
        CancellationToken ct)
    {
        if (file is null)
            return BadRequest(new { error = "Fayl seçilməyib." });

        await using var content = file.OpenReadStream();
        var result = await transfer.ImportAsync(content, file.FileName, mode, apply, ct);
        if (result.Succeeded && result.Value!.Applied)
        {
            await _cache.EvictByTagAsync(OutputCachePolicies.Schedule, ct);
            // Yeni qruplar fakültə siyahısında (qeydiyyat, cədvəl seçimi) dərhal görünsün.
            if (result.Value.NewGroups.Count > 0)
                await _cache.EvictByTagAsync(OutputCachePolicies.Academic, ct);
        }
        return result.ToActionResult(this);
    }

    /// <summary>Cədvəldə artıq olan otaq və müəllim toqquşmaları — yoxlama əlavə olunmazdan əvvəl yazılmış dərslər üçün.</summary>
    [Authorize(Roles = Roles.Admin)]
    [HttpGet("conflicts")]
    public async Task<ActionResult<List<ScheduleConflictDto>>> Conflicts(CancellationToken ct) =>
        Ok(await _schedule.GetConflictsAsync(ct));

    /// <summary>İdxal formatında fayl: bütün cədvəl və ya bir qrup (<c>groupId</c>), <c>format=csv</c> ilə CSV.</summary>
    [Authorize(Roles = Roles.Admin)]
    [HttpGet("export")]
    public async Task<ActionResult> Export([FromQuery] int? groupId, [FromQuery] string? format, [FromServices] IScheduleTransferService transfer, CancellationToken ct)
    {
        var export = await transfer.ExportAsync(groupId, string.Equals(format, "csv", StringComparison.OrdinalIgnoreCase), ct);
        return File(export.Content, export.ContentType, export.FileName);
    }

    [Authorize(Roles = Roles.Admin)]
    [HttpPost("copy")]
    public async Task<ActionResult> Copy(CopyScheduleRequest request, [FromServices] IScheduleTransferService transfer, CancellationToken ct) =>
        await EvictAfterAsync(await transfer.CopyAsync(request, ct), ct);

    /// <summary>
    /// Qrupun cədvəli iCalendar (.ics) faylı kimi: Google, Apple və Outlook təqviminə əlavə olunur. Qrup cədvəli
    /// açıqdır, ona görə təqvim bu ünvana abunə də ola bilər — cədvəl dəyişəndə təqvim özü yenilənir.
    /// </summary>
    [OutputCache(PolicyName = OutputCachePolicies.Schedule)]
    [HttpGet("groups/{groupId:int}/ical")]
    public async Task<ActionResult> GroupCalendar(int groupId, [FromServices] IScheduleDocuments documents, CancellationToken ct) =>
        FileOrNotFound(await documents.GroupCalendarAsync(groupId, ct));

    /// <summary>Qrupun cədvəli PDF kimi (A4, albom): <c>week=ust|alt</c> yalnız o həftəni, boşdursa hər ikisini göstərir.</summary>
    [OutputCache(PolicyName = OutputCachePolicies.Schedule)]
    [HttpGet("groups/{groupId:int}/pdf")]
    public async Task<ActionResult> GroupPdf(int groupId, [FromQuery] string? week, [FromServices] IScheduleDocuments documents, CancellationToken ct) =>
        FileOrNotFound(await documents.GroupPdfAsync(groupId, ParseWeek(week), ct));

    [Authorize(Roles = Roles.Teacher)]
    [HttpGet("mine/ical")]
    public async Task<ActionResult> MyCalendar([FromServices] IScheduleDocuments documents, CancellationToken ct) =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var teacherId)
            ? FileOrNotFound(await documents.TeacherCalendarAsync(teacherId, ct))
            : Unauthorized();

    [Authorize(Roles = Roles.Teacher)]
    [HttpGet("mine/pdf")]
    public async Task<ActionResult> MyPdf([FromQuery] string? week, [FromServices] IScheduleDocuments documents, CancellationToken ct) =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var teacherId)
            ? FileOrNotFound(await documents.TeacherPdfAsync(teacherId, ParseWeek(week), ct))
            : Unauthorized();

    private static WeekType ParseWeek(string? week) => week?.ToLowerInvariant() switch
    {
        "ust" or "upper" => WeekType.Upper,
        "alt" or "lower" => WeekType.Lower,
        _ => WeekType.Both
    };

    private ActionResult FileOrNotFound(ScheduleExport? export) =>
        export is null ? NotFound() : File(export.Content, export.ContentType, export.FileName);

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
