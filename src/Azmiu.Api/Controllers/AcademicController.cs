using Azmiu.Api.Academic;
using Azmiu.Api.Auth;
using Azmiu.Api.Common;
using Azmiu.Shared.Dtos.Academic;
using Azmiu.Shared.Dtos.Schedule;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Azmiu.Api.Controllers;

[ApiController]
[Route("api/academic")]
public class AcademicController : ControllerBase
{
    private readonly IAcademicService _academic;
    private readonly ISemesterService _semester;

    public AcademicController(IAcademicService academic, ISemesterService semester)
    {
        _academic = academic;
        _semester = semester;
    }

    [HttpGet("faculties")]
    public async Task<ActionResult<List<FacultyDto>>> GetFaculties(CancellationToken ct) =>
        Ok(await _academic.GetFacultiesAsync(ct));

    [HttpGet("groups/{id:int}")]
    public async Task<ActionResult<GroupDto>> GetGroup(int id, CancellationToken ct)
    {
        var group = await _academic.GetGroupAsync(id, ct);
        return group is null ? NotFound() : Ok(group);
    }

    [Authorize(Roles = Roles.Admin)]
    [HttpPost("groups")]
    public async Task<ActionResult> CreateGroup(CreateGroupRequest request, CancellationToken ct) =>
        (await _academic.CreateGroupAsync(request, ct)).ToActionResult(this);

    [Authorize(Roles = Roles.Admin)]
    [HttpDelete("groups/{id:int}")]
    public async Task<ActionResult> DeleteGroup(int id, CancellationToken ct) =>
        (await _academic.DeleteGroupAsync(id, ct)).ToActionResult(this);

    [HttpGet("semester")]
    public async Task<ActionResult<SemesterSettingsDto>> GetSemester(CancellationToken ct) =>
        Ok(await _semester.GetAsync(ct));

    [Authorize(Roles = Roles.Admin)]
    [HttpPut("semester")]
    public async Task<ActionResult<SemesterSettingsDto>> UpdateSemester(SemesterSettingsDto settings, CancellationToken ct) =>
        Ok(await _semester.UpdateAsync(settings, ct));
}
