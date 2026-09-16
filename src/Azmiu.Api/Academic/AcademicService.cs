using Azmiu.Api.Common;
using Azmiu.Api.Data;
using Azmiu.Api.Entities;
using Azmiu.Shared.Dtos.Academic;
using Microsoft.EntityFrameworkCore;

namespace Azmiu.Api.Academic;

public interface IAcademicService
{
    Task<List<FacultyDto>> GetFacultiesAsync(CancellationToken ct = default);
    Task<GroupDto?> GetGroupAsync(int id, CancellationToken ct = default);
    Task<ServiceResult<GroupDto>> CreateGroupAsync(CreateGroupRequest request, CancellationToken ct = default);
    Task<ServiceResult<bool>> DeleteGroupAsync(int id, CancellationToken ct = default);
}

public class AcademicService : IAcademicService
{
    private readonly AppDbContext _db;

    public AcademicService(AppDbContext db) => _db = db;

    public async Task<List<FacultyDto>> GetFacultiesAsync(CancellationToken ct = default)
    {
        var faculties = await _db.Faculties
            .AsNoTracking()
            .OrderBy(f => f.SortOrder).ThenBy(f => f.Name)
            .Select(f => new FacultyDto { Id = f.Id, Name = f.Name })
            .ToListAsync(ct);

        var groups = await _db.Groups
            .AsNoTracking()
            .OrderBy(g => g.Course).ThenBy(g => g.Code)
            .Select(g => new GroupDto
            {
                Id = g.Id,
                Code = g.Code,
                Course = g.Course,
                FacultyId = g.FacultyId,
                FacultyName = g.Faculty!.Name,
                LessonCount = g.Lessons.Count
            })
            .ToListAsync(ct);

        foreach (var faculty in faculties)
            faculty.Groups = groups.Where(g => g.FacultyId == faculty.Id).ToList();

        return faculties;
    }

    public Task<GroupDto?> GetGroupAsync(int id, CancellationToken ct = default) =>
        _db.Groups
            .AsNoTracking()
            .Where(g => g.Id == id)
            .Select(g => new GroupDto
            {
                Id = g.Id,
                Code = g.Code,
                Course = g.Course,
                FacultyId = g.FacultyId,
                FacultyName = g.Faculty!.Name,
                LessonCount = g.Lessons.Count
            })
            .FirstOrDefaultAsync(ct);

    public async Task<ServiceResult<GroupDto>> CreateGroupAsync(CreateGroupRequest request, CancellationToken ct = default)
    {
        var code = request.Code.Trim().ToUpperInvariant();
        if (code.Length == 0)
            return ServiceResult<GroupDto>.Invalid("Qrup kodu vacibdir.");

        if (!await _db.Faculties.AnyAsync(f => f.Id == request.FacultyId, ct))
            return ServiceResult<GroupDto>.Invalid("Fakültə tapılmadı.");

        if (await _db.Groups.AnyAsync(g => g.Code == code, ct))
            return ServiceResult<GroupDto>.Invalid($"«{code}» kodlu qrup artıq mövcuddur.");

        var group = new StudyGroup { Code = code, Course = request.Course, FacultyId = request.FacultyId };
        _db.Groups.Add(group);
        await _db.SaveChangesAsync(ct);

        return ServiceResult<GroupDto>.Ok((await GetGroupAsync(group.Id, ct))!);
    }

    public async Task<ServiceResult<bool>> DeleteGroupAsync(int id, CancellationToken ct = default)
    {
        var group = await _db.Groups.FirstOrDefaultAsync(g => g.Id == id, ct);
        if (group is null)
            return ServiceResult<bool>.NotFound("Qrup tapılmadı.");

        _db.Groups.Remove(group);
        await _db.SaveChangesAsync(ct);
        return ServiceResult<bool>.Ok(true);
    }
}
