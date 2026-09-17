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

    // Qrup və semestr dəyişikliyi həftə tipini və qrupların cədvəlini də dəyişir.
    private async Task EvictAsync(CancellationToken ct)
    {
        await _cache.EvictByTagAsync(OutputCachePolicies.Academic, ct);
        await _cache.EvictByTagAsync(OutputCachePolicies.Schedule, ct);
    }
}
