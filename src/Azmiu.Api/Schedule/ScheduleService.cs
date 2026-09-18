using System.Linq.Expressions;
using Azmiu.Api.Academic;
using Azmiu.Api.Audit;
using Azmiu.Api.Auth;
using Azmiu.Api.Common;
using Azmiu.Api.Data;
using Azmiu.Api.Entities;
using Azmiu.Shared;
using Azmiu.Shared.Academic;
using Azmiu.Shared.Dtos.Admin;
using Azmiu.Shared.Dtos.Schedule;
using Azmiu.Shared.Enums;
using Microsoft.EntityFrameworkCore;

namespace Azmiu.Api.Schedule;

public interface IScheduleService
{
    Task<ServiceResult<GroupScheduleDto>> GetGroupScheduleAsync(int groupId, DateOnly date, CancellationToken ct = default);
    Task<ServiceResult<TeacherScheduleDto>> GetTeacherScheduleAsync(Guid teacherId, DateOnly date, CancellationToken ct = default);
    Task<ServiceResult<LessonDto>> CreateLessonAsync(LessonUpsertRequest request, CancellationToken ct = default);
    Task<ServiceResult<LessonDto>> UpdateLessonAsync(int id, LessonUpsertRequest request, CancellationToken ct = default);
    Task<ServiceResult<bool>> DeleteLessonAsync(int id, CancellationToken ct = default);
}

public class ScheduleService : IScheduleService
{
    private readonly AppDbContext _db;
    private readonly IAcademicService _academic;
    private readonly ISemesterService _semester;
    private readonly IAuditService _audit;

    public ScheduleService(AppDbContext db, IAcademicService academic, ISemesterService semester, IAuditService audit)
    {
        _db = db;
        _academic = academic;
        _semester = semester;
        _audit = audit;
    }

    public async Task<ServiceResult<GroupScheduleDto>> GetGroupScheduleAsync(int groupId, DateOnly date, CancellationToken ct = default)
    {
        var group = await _academic.GetGroupAsync(groupId, ct);
        if (group is null)
            return ServiceResult<GroupScheduleDto>.NotFound("Qrup tapılmadı.");

        var lessons = await _db.Lessons
            .AsNoTracking()
            .Where(l => l.GroupId == groupId)
            .OrderBy(l => l.DayOfWeek).ThenBy(l => l.PairNumber).ThenBy(l => l.WeekType)
            .Select(AsDto)
            .ToListAsync(ct);

        return ServiceResult<GroupScheduleDto>.Ok(new GroupScheduleDto
        {
            Group = group,
            Week = await _semester.GetWeekInfoAsync(date, ct),
            Lessons = lessons
        });
    }

    /// <summary>
    /// Müəllimin bütün qruplardakı dərsləri. Dərs müəllimə adı ilə yox, admin cədvəldə hesabı seçəndə bağlanır —
    /// adlar («dos. A. Məmmədova» / «A. Məmmədova») eyni yazılmaya bilər.
    /// </summary>
    public async Task<ServiceResult<TeacherScheduleDto>> GetTeacherScheduleAsync(Guid teacherId, DateOnly date, CancellationToken ct = default)
    {
        var name = await _db.Users.Where(u => u.Id == teacherId).Select(u => u.FullName).FirstOrDefaultAsync(ct);
        if (name is null)
            return ServiceResult<TeacherScheduleDto>.NotFound("Müəllim tapılmadı.");

        var lessons = await _db.Lessons
            .AsNoTracking()
            .Where(l => l.TeacherId == teacherId)
            .Select(AsDto)
            .ToListAsync(ct);

        return ServiceResult<TeacherScheduleDto>.Ok(new TeacherScheduleDto
        {
            TeacherName = name,
            Week = await _semester.GetWeekInfoAsync(date, ct),
            Lessons = lessons
                .OrderBy(l => l.DayOfWeek).ThenBy(l => l.PairNumber).ThenBy(l => l.WeekType)
                .ThenBy(l => l.GroupCode, StringComparer.Ordinal)
                .ToList()
        });
    }

    public async Task<ServiceResult<LessonDto>> CreateLessonAsync(LessonUpsertRequest request, CancellationToken ct = default)
    {
        var error = await ValidateAsync(null, request, ct);
        if (error is not null)
            return ServiceResult<LessonDto>.Invalid(error);

        var lesson = new Lesson { CreatedAt = DateTime.UtcNow };
        Apply(lesson, request, await TeacherNameAsync(request, ct));
        _db.Lessons.Add(lesson);
        await _db.SaveChangesAsync(ct);

        await _audit.LogAsync(AuditActions.LessonCreated, "Lesson", lesson.Id.ToString(), await DescribeAsync(lesson, ct), ct);

        return ServiceResult<LessonDto>.Ok(ToDto(lesson));
    }

    public async Task<ServiceResult<LessonDto>> UpdateLessonAsync(int id, LessonUpsertRequest request, CancellationToken ct = default)
    {
        var lesson = await _db.Lessons.FirstOrDefaultAsync(l => l.Id == id, ct);
        if (lesson is null)
            return ServiceResult<LessonDto>.NotFound("Dərs tapılmadı.");

        var error = await ValidateAsync(id, request, ct);
        if (error is not null)
            return ServiceResult<LessonDto>.Invalid(error);

        Apply(lesson, request, await TeacherNameAsync(request, ct));
        await _db.SaveChangesAsync(ct);

        await _audit.LogAsync(AuditActions.LessonUpdated, "Lesson", lesson.Id.ToString(), await DescribeAsync(lesson, ct), ct);
        return ServiceResult<LessonDto>.Ok(ToDto(lesson));
    }

    public async Task<ServiceResult<bool>> DeleteLessonAsync(int id, CancellationToken ct = default)
    {
        var lesson = await _db.Lessons.FirstOrDefaultAsync(l => l.Id == id, ct);
        if (lesson is null)
            return ServiceResult<bool>.NotFound("Dərs tapılmadı.");

        var description = await DescribeAsync(lesson, ct);
        _db.Lessons.Remove(lesson);
        await _db.SaveChangesAsync(ct);

        await _audit.LogAsync(AuditActions.LessonDeleted, "Lesson", id.ToString(), description, ct);
        return ServiceResult<bool>.Ok(true);
    }

    /// <summary>Audit jurnalında dərsi tanıdan sətir: «MHN-1 · Riyaziyyat · Ç.a. 2-ci para».</summary>
    private async Task<string> DescribeAsync(Lesson lesson, CancellationToken ct)
    {
        var groupCode = await _db.Groups
            .Where(g => g.Id == lesson.GroupId)
            .Select(g => g.Code)
            .FirstOrDefaultAsync(ct) ?? lesson.GroupId.ToString();

        return $"{groupCode} · {lesson.Subject} · {SemesterCalendar.DayName(lesson.DayOfWeek)} {lesson.PairNumber}-ci para";
    }

    private async Task<string?> ValidateAsync(int? lessonId, LessonUpsertRequest request, CancellationToken ct)
    {
        if (!Enum.IsDefined(request.WeekType) || !Enum.IsDefined(request.LessonType))
            return "Dərs növü və ya həftə düzgün deyil.";

        if (request.EndTime <= request.StartTime)
            return "Dərsin bitmə vaxtı başlama vaxtından sonra olmalıdır.";

        if (!await _db.Groups.AnyAsync(g => g.Id == request.GroupId, ct))
            return "Qrup tapılmadı.";

        // Dərs yalnız müəllim hesabına bağlana bilər — tələbə və ya admin hesabına yox.
        if (request.TeacherId is { } teacherId)
        {
            var isTeacher = await (
                from userRole in _db.UserRoles
                join role in _db.Roles on userRole.RoleId equals role.Id
                where userRole.UserId == teacherId && role.Name == Roles.Teacher
                select userRole).AnyAsync(ct);
            if (!isTeacher)
                return "Müəllim hesabı tapılmadı.";
        }

        // Eyni para üçün üst və alt həftə ayrı dərs ola bilər, "hər həftə" isə hər ikisini tutur.
        // Müəllim üçün toqquşma yoxlanılmır: mühazirə eyni vaxtda bir neçə qrupa (axına) keçirilə bilər.
        var clash = await _db.Lessons
            .Where(l => l.GroupId == request.GroupId
                        && l.DayOfWeek == request.DayOfWeek
                        && l.PairNumber == request.PairNumber
                        && (lessonId == null || l.Id != lessonId)
                        && (l.WeekType == WeekType.Both || request.WeekType == WeekType.Both || l.WeekType == request.WeekType))
            .Select(l => new { l.Subject, l.WeekType })
            .FirstOrDefaultAsync(ct);

        return clash is null
            ? null
            : $"Bu parada qrupun artıq dərsi var: «{clash.Subject}» ({Labels.Week(clash.WeekType).ToLowerInvariant()}).";
    }

    /// <summary>Hesab seçilib, amma ad yazılmayıbsa, cədvəldə hesabdakı ad göstərilir.</summary>
    private async Task<string?> TeacherNameAsync(LessonUpsertRequest request, CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(request.Teacher))
            return request.Teacher.Trim();

        return request.TeacherId is { } teacherId
            ? await _db.Users.Where(u => u.Id == teacherId).Select(u => u.FullName).FirstOrDefaultAsync(ct)
            : null;
    }

    private static void Apply(Lesson lesson, LessonUpsertRequest request, string? teacherName)
    {
        lesson.GroupId = request.GroupId;
        lesson.DayOfWeek = request.DayOfWeek;
        lesson.PairNumber = request.PairNumber;
        lesson.StartTime = request.StartTime;
        lesson.EndTime = request.EndTime;
        lesson.Subject = request.Subject.Trim();
        lesson.Teacher = teacherName;
        lesson.TeacherId = request.TeacherId;
        lesson.Room = string.IsNullOrWhiteSpace(request.Room) ? null : request.Room.Trim();
        lesson.LessonType = request.LessonType;
        lesson.WeekType = request.WeekType;
    }

    /// <summary>Bazadan oxuyanda — qrup kodu da gəlir (müəllimin cədvəli dərsləri qruplara görə göstərir).</summary>
    private static readonly Expression<Func<Lesson, LessonDto>> AsDto = l => new LessonDto
    {
        Id = l.Id,
        GroupId = l.GroupId,
        GroupCode = l.Group!.Code,
        DayOfWeek = l.DayOfWeek,
        PairNumber = l.PairNumber,
        StartTime = l.StartTime,
        EndTime = l.EndTime,
        Subject = l.Subject,
        Teacher = l.Teacher,
        TeacherId = l.TeacherId,
        Room = l.Room,
        LessonType = l.LessonType,
        WeekType = l.WeekType
    };

    private static LessonDto ToDto(Lesson l) => new()
    {
        Id = l.Id,
        GroupId = l.GroupId,
        DayOfWeek = l.DayOfWeek,
        PairNumber = l.PairNumber,
        StartTime = l.StartTime,
        EndTime = l.EndTime,
        Subject = l.Subject,
        Teacher = l.Teacher,
        TeacherId = l.TeacherId,
        Room = l.Room,
        LessonType = l.LessonType,
        WeekType = l.WeekType
    };
}
