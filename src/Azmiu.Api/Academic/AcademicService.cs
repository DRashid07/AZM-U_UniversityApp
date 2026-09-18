using Azmiu.Api.Audit;
using Azmiu.Api.Common;
using Azmiu.Api.Data;
using Azmiu.Api.Entities;
using Azmiu.Api.Storage;
using Azmiu.Shared.Dtos.Academic;
using Azmiu.Shared.Dtos.Admin;
using Microsoft.EntityFrameworkCore;

namespace Azmiu.Api.Academic;

public interface IAcademicService
{
    Task<List<FacultyDto>> GetFacultiesAsync(CancellationToken ct = default);
    Task<GroupDto?> GetGroupAsync(int id, CancellationToken ct = default);
    Task<ServiceResult<FacultyDto>> CreateFacultyAsync(CreateFacultyRequest request, CancellationToken ct = default);
    Task<ServiceResult<bool>> DeleteFacultyAsync(int id, CancellationToken ct = default);
    Task<ServiceResult<FacultyDto>> UpdateFacultyAsync(int id, CreateFacultyRequest request, CancellationToken ct = default);
    Task<ServiceResult<GroupDto>> CreateGroupAsync(CreateGroupRequest request, CancellationToken ct = default);
    Task<ServiceResult<GroupDto>> UpdateGroupAsync(int id, CreateGroupRequest request, CancellationToken ct = default);
    Task<AdvanceCoursesResultDto> AdvanceCoursesAsync(CancellationToken ct = default);
    Task<GroupUsageDto?> GetGroupUsageAsync(int id, CancellationToken ct = default);
    Task<ServiceResult<bool>> DeleteGroupAsync(int id, CancellationToken ct = default);
}

public class AcademicService : IAcademicService
{
    private readonly AppDbContext _db;
    private readonly IAuditService _audit;
    private readonly IFileStorage _storage;
    private readonly ILogger<AcademicService> _logger;

    public AcademicService(AppDbContext db, IAuditService audit, IFileStorage storage, ILogger<AcademicService> logger)
    {
        _db = db;
        _audit = audit;
        _storage = storage;
        _logger = logger;
    }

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

    /// <summary>
    /// Fakültələr yalnız demo seed ilə gəlirdi — produksiyada (demo söndürülü) admin onları burada yaradır,
    /// əks halda qrup da yaradıla bilmir və tələbələr qeydiyyatdan keçə bilmir.
    /// </summary>
    public async Task<ServiceResult<FacultyDto>> CreateFacultyAsync(CreateFacultyRequest request, CancellationToken ct = default)
    {
        var name = request.Name.Trim();
        if (name.Length < 3)
            return ServiceResult<FacultyDto>.Invalid("Fakültənin adı ən azı 3 simvol olmalıdır.");

        // Müqayisə yaddaşda aparılır: SQLite-ın lower()-i yalnız ASCII ilə işləyir, PostgreSQL-inki isə Unicode ilə —
        // "İnşaat" / "İNŞAAT" hər iki bazada eyni cür təkrar sayılsın.
        var existingNames = await _db.Faculties.Select(f => f.Name).ToListAsync(ct);
        if (existingNames.Any(existing => string.Equals(existing, name, StringComparison.OrdinalIgnoreCase)))
            return ServiceResult<FacultyDto>.Invalid($"«{name}» fakültəsi artıq mövcuddur.");

        var sortOrder = await _db.Faculties.AnyAsync(ct)
            ? await _db.Faculties.MaxAsync(f => f.SortOrder, ct) + 1
            : 1;

        var faculty = new Faculty { Name = name, SortOrder = sortOrder };
        _db.Faculties.Add(faculty);
        await _db.SaveChangesAsync(ct);

        await _audit.LogAsync(AuditActions.FacultyCreated, "Faculty", faculty.Id.ToString(), faculty.Name, ct);

        return ServiceResult<FacultyDto>.Ok(new FacultyDto { Id = faculty.Id, Name = faculty.Name });
    }

    public async Task<ServiceResult<FacultyDto>> UpdateFacultyAsync(int id, CreateFacultyRequest request, CancellationToken ct = default)
    {
        var faculty = await _db.Faculties.FirstOrDefaultAsync(f => f.Id == id, ct);
        if (faculty is null)
            return ServiceResult<FacultyDto>.NotFound("Fakültə tapılmadı.");

        var name = request.Name.Trim();
        if (name.Length < 3)
            return ServiceResult<FacultyDto>.Invalid("Fakültənin adı ən azı 3 simvol olmalıdır.");

        var otherNames = await _db.Faculties.Where(f => f.Id != id).Select(f => f.Name).ToListAsync(ct);
        if (otherNames.Any(existing => string.Equals(existing, name, StringComparison.OrdinalIgnoreCase)))
            return ServiceResult<FacultyDto>.Invalid($"«{name}» fakültəsi artıq mövcuddur.");

        var oldName = faculty.Name;
        faculty.Name = name;
        await _db.SaveChangesAsync(ct);

        await _audit.LogAsync(AuditActions.FacultyUpdated, "Faculty", id.ToString(), $"{oldName} → {name}", ct);
        return ServiceResult<FacultyDto>.Ok(new FacultyDto { Id = faculty.Id, Name = faculty.Name });
    }

    public async Task<ServiceResult<bool>> DeleteFacultyAsync(int id, CancellationToken ct = default)
    {
        var faculty = await _db.Faculties.FirstOrDefaultAsync(f => f.Id == id, ct);
        if (faculty is null)
            return ServiceResult<bool>.NotFound("Fakültə tapılmadı.");

        // Qrupları olan fakültə silinmir: əvvəlcə qruplar (və cədvəlləri) silinməlidir.
        var groupCount = await _db.Groups.CountAsync(g => g.FacultyId == id, ct);
        if (groupCount > 0)
            return ServiceResult<bool>.Invalid($"Fakültədə {groupCount} qrup var — əvvəlcə onları silin.");

        _db.Faculties.Remove(faculty);
        await _db.SaveChangesAsync(ct);

        await _audit.LogAsync(AuditActions.FacultyDeleted, "Faculty", id.ToString(), faculty.Name, ct);
        return ServiceResult<bool>.Ok(true);
    }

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

        await _audit.LogAsync(AuditActions.GroupCreated, "StudyGroup", group.Id.ToString(), $"{code} · {group.Course}-ci kurs", ct);

        return ServiceResult<GroupDto>.Ok((await GetGroupAsync(group.Id, ct))!);
    }

    /// <summary>Kod, kurs və fakültə dəyişə bilir; tələbələr, cədvəl və bulud qrupla birlikdə qalır.</summary>
    public async Task<ServiceResult<GroupDto>> UpdateGroupAsync(int id, CreateGroupRequest request, CancellationToken ct = default)
    {
        var group = await _db.Groups.FirstOrDefaultAsync(g => g.Id == id, ct);
        if (group is null)
            return ServiceResult<GroupDto>.NotFound("Qrup tapılmadı.");

        var code = request.Code.Trim().ToUpperInvariant();
        if (code.Length == 0)
            return ServiceResult<GroupDto>.Invalid("Qrup kodu vacibdir.");
        if (request.Course is < 1 or > 6)
            return ServiceResult<GroupDto>.Invalid("Kurs 1–6 arası olmalıdır.");
        if (!await _db.Faculties.AnyAsync(f => f.Id == request.FacultyId, ct))
            return ServiceResult<GroupDto>.Invalid("Fakültə tapılmadı.");
        if (await _db.Groups.AnyAsync(g => g.Id != id && g.Code == code, ct))
            return ServiceResult<GroupDto>.Invalid($"«{code}» kodlu qrup artıq mövcuddur.");

        var before = $"{group.Code} · {group.Course}-ci kurs";
        group.Code = code;
        group.Course = request.Course;
        group.FacultyId = request.FacultyId;
        await _db.SaveChangesAsync(ct);

        await _audit.LogAsync(AuditActions.GroupUpdated, "StudyGroup", id.ToString(), $"{before} → {code} · {group.Course}-ci kurs", ct);
        return ServiceResult<GroupDto>.Ok((await GetGroupAsync(id, ct))!);
    }

    /// <summary>
    /// Yeni tədris ili: hər qrupun kursu bir vahid artır. Qrup kodu (qəbul ili ilə) və tələbələri qalır — tələbələrə
    /// heç nə etmək lazım gəlmir. Artıq 6-cı kursda olan qruplar dəyişmir (adətən məzun qrupudur, admin silir).
    /// </summary>
    public async Task<AdvanceCoursesResultDto> AdvanceCoursesAsync(CancellationToken ct = default)
    {
        const int lastCourse = 6;
        var atLast = await _db.Groups.Where(g => g.Course >= lastCourse).OrderBy(g => g.Code).Select(g => g.Code).ToListAsync(ct);
        var advanced = await _db.Groups.Where(g => g.Course < lastCourse)
            .ExecuteUpdateAsync(s => s.SetProperty(g => g.Course, g => g.Course + 1), ct);

        await _audit.LogAsync(AuditActions.CoursesAdvanced, "StudyGroup", null,
            $"{advanced} qrup növbəti kursa keçdi" + (atLast.Count > 0 ? $"; son kursda qalanlar: {string.Join(", ", atLast)}" : string.Empty), ct);

        return new AdvanceCoursesResultDto { Advanced = advanced, AtLastCourse = atLast };
    }

    /// <summary>
    /// Silmədən əvvəl admin görsün: qrupla birlikdə dərslər və buluddakı hər şey (fənlər, materiallar,
    /// tapşırıqlar, tələbələrin işləri) silinir, tələbələr isə qrupsuz qalır və girişdə yeni qrup seçir.
    /// </summary>
    public async Task<GroupUsageDto?> GetGroupUsageAsync(int id, CancellationToken ct = default)
    {
        var group = await _db.Groups.AsNoTracking()
            .Where(g => g.Id == id)
            .Select(g => new { g.Id, g.Code, Lessons = g.Lessons.Count })
            .FirstOrDefaultAsync(ct);
        if (group is null)
            return null;

        return new GroupUsageDto
        {
            GroupId = group.Id,
            Code = group.Code,
            Lessons = group.Lessons,
            Students = await _db.Users.CountAsync(u => u.GroupId == id, ct),
            Courses = await _db.Courses.CountAsync(c => c.GroupId == id, ct),
            Materials = await _db.CourseMaterials.CountAsync(m => m.Course!.GroupId == id, ct),
            Assignments = await _db.Assignments.CountAsync(a => a.Course!.GroupId == id, ct),
            Submissions = await _db.Submissions.CountAsync(s => s.Assignment!.Course!.GroupId == id, ct)
        };
    }

    public async Task<ServiceResult<bool>> DeleteGroupAsync(int id, CancellationToken ct = default)
    {
        var group = await _db.Groups.FirstOrDefaultAsync(g => g.Id == id, ct);
        if (group is null)
            return ServiceResult<bool>.NotFound("Qrup tapılmadı.");

        // Qrupla birlikdə onun fənləri də silinir (cascade) — həmin fənlərin faylları anbarda qalmasın.
        // Tələbə hesabları qalır (GroupId → null): növbəti girişdə onlardan yeni qrup seçmələri istənir.
        var courseIds = await _db.Courses.Where(c => c.GroupId == id).Select(c => c.Id).ToListAsync(ct);
        var students = await _db.Users.CountAsync(u => u.GroupId == id, ct);

        _db.Groups.Remove(group);
        await _db.SaveChangesAsync(ct);

        foreach (var courseId in courseIds)
        {
            try
            {
                await _storage.DeletePrefixAsync(StoragePaths.Course(courseId), ct);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Silinən qrupun fənn faylları qaldı: {CourseId}", courseId);
            }
        }

        await _audit.LogAsync(AuditActions.GroupDeleted, "StudyGroup", id.ToString(),
            students > 0 ? $"{group.Code} · {students} tələbə qrupsuz qaldı" : group.Code, ct);
        return ServiceResult<bool>.Ok(true);
    }
}
