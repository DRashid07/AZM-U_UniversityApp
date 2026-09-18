using Azmiu.Api.Academic;
using Azmiu.Api.Auth;
using Azmiu.Api.Common;
using Azmiu.Api.Hosting;
using Azmiu.Shared.Dtos.Academic;
using Azmiu.Shared.Dtos.Schedule;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OutputCaching;

namespace Azmiu.Api.Controllers;

[ApiController]
[Route("api/academic")]
public class AcademicController : ControllerBase
{
    private readonly IAcademicService _academic;
    private readonly ISemesterService _semester;
    private readonly IOutputCacheStore _cache;

    public AcademicController(IAcademicService academic, ISemesterService semester, IOutputCacheStore cache)
    {
        _academic = academic;
        _semester = semester;
        _cache = cache;
    }

    [OutputCache(PolicyName = OutputCachePolicies.Academic)]
    [HttpGet("faculties")]
    public async Task<ActionResult<List<FacultyDto>>> GetFaculties(CancellationToken ct) =>
        Ok(await _academic.GetFacultiesAsync(ct));

    [OutputCache(PolicyName = OutputCachePolicies.Academic)]
    [HttpGet("groups/{id:int}")]
    public async Task<ActionResult<GroupDto>> GetGroup(int id, CancellationToken ct)
    {
        var group = await _academic.GetGroupAsync(id, ct);
        return group is null ? NotFound() : Ok(group);
    }

    [Authorize(Roles = Roles.Admin)]
    [HttpPost("faculties")]
    public async Task<ActionResult> CreateFaculty(CreateFacultyRequest request, CancellationToken ct)
    {
        var result = await _academic.CreateFacultyAsync(request, ct);
        await EvictAsync(ct);
        return result.ToActionResult(this);
    }

    [Authorize(Roles = Roles.Admin)]
    [HttpPut("faculties/{id:int}")]
    public async Task<ActionResult> UpdateFaculty(int id, CreateFacultyRequest request, CancellationToken ct)
    {
        var result = await _academic.UpdateFacultyAsync(id, request, ct);
        await EvictAsync(ct);
        return result.ToActionResult(this);
    }

    [Authorize(Roles = Roles.Admin)]
    [HttpDelete("faculties/{id:int}")]
    public async Task<ActionResult> DeleteFaculty(int id, CancellationToken ct)
    {
        var result = await _academic.DeleteFacultyAsync(id, ct);
        await EvictAsync(ct);
        return result.ToActionResult(this);
    }

    [Authorize(Roles = Roles.Admin)]
    [HttpPost("groups")]
    public async Task<ActionResult> CreateGroup(CreateGroupRequest request, CancellationToken ct)
    {
        var result = await _academic.CreateGroupAsync(request, ct);
        await EvictAsync(ct);
        return result.ToActionResult(this);
    }

    [Authorize(Roles = Roles.Admin)]
    [HttpPut("groups/{id:int}")]
    public async Task<ActionResult> UpdateGroup(int id, CreateGroupRequest request, CancellationToken ct)
    {
        var result = await _academic.UpdateGroupAsync(id, request, ct);
        await EvictAsync(ct);
        return result.ToActionResult(this);
    }

    /// <summary>Yeni tədris ili: bütün qrupların kursu bir vahid artır.</summary>
    [Authorize(Roles = Roles.Admin)]
    [HttpPost("groups/advance-course")]
    public async Task<ActionResult<AdvanceCoursesResultDto>> AdvanceCourses(CancellationToken ct)
    {
        var result = await _academic.AdvanceCoursesAsync(ct);
        await EvictAsync(ct);
        return Ok(result);
    }

    [Authorize(Roles = Roles.Admin)]
    [HttpGet("groups/{id:int}/usage")]
    public async Task<ActionResult<GroupUsageDto>> GetGroupUsage(int id, CancellationToken ct)
    {
        var usage = await _academic.GetGroupUsageAsync(id, ct);
        return usage is null ? NotFound(new { error = "Qrup tapılmadı." }) : Ok(usage);
    }

    [Authorize(Roles = Roles.Admin)]
    [HttpDelete("groups/{id:int}")]
    public async Task<ActionResult> DeleteGroup(int id, CancellationToken ct)
    {
        var result = await _academic.DeleteGroupAsync(id, ct);
        await EvictAsync(ct);
        return result.ToActionResult(this);
    }

    [OutputCache(PolicyName = OutputCachePolicies.Academic)]
    [HttpGet("semester")]
    public async Task<ActionResult<SemesterSettingsDto>> GetSemester(CancellationToken ct) =>
        Ok(await _semester.GetAsync(ct));

    [Authorize(Roles = Roles.Admin)]
    [HttpPut("semester")]
    public async Task<ActionResult<SemesterSettingsDto>> UpdateSemester(SemesterSettingsDto settings, CancellationToken ct)
    {
        var updated = await _semester.UpdateAsync(settings, ct);
        await EvictAsync(ct);
        return Ok(updated);
    }

    [OutputCache(PolicyName = OutputCachePolicies.Academic)]
    [HttpGet("holidays")]
    public async Task<ActionResult<List<HolidayDto>>> GetHolidays(CancellationToken ct) =>
        Ok(await _semester.GetHolidaysAsync(ct));

    [Authorize(Roles = Roles.Admin)]
    [HttpPost("holidays")]
    public async Task<ActionResult> CreateHoliday(CreateHolidayRequest request, CancellationToken ct)
    {
        var result = await _semester.CreateHolidayAsync(request, ct);
        await EvictAsync(ct);
        return result.ToActionResult(this);
    }

    [Authorize(Roles = Roles.Admin)]
    [HttpDelete("holidays/{id:int}")]
    public async Task<ActionResult> DeleteHoliday(int id, CancellationToken ct)
    {
        var result = await _semester.DeleteHolidayAsync(id, ct);
        await EvictAsync(ct);
        return result.ToActionResult(this);
    }

    // Qrup, semestr və bayram dəyişikliyi həftə məlumatını və qrupların cədvəlini də dəyişir.
    private async Task EvictAsync(CancellationToken ct)
    {
        await _cache.EvictByTagAsync(OutputCachePolicies.Academic, ct);
        await _cache.EvictByTagAsync(OutputCachePolicies.Schedule, ct);
    }
}
