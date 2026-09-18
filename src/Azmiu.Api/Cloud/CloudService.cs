using Azmiu.Api.Audit;
using Azmiu.Api.Common;
using Azmiu.Api.Data;
using Azmiu.Api.Email;
using Azmiu.Api.Entities;
using Azmiu.Api.Notifications;
using Azmiu.Api.Storage;
using Azmiu.Shared.Dtos.Admin;
using Azmiu.Shared.Dtos.Cloud;
using Azmiu.Shared.Dtos.Notifications;
using Azmiu.Shared.Enums;
using Microsoft.EntityFrameworkCore;

namespace Azmiu.Api.Cloud;

/// <summary>
/// Tələbə buludu: müəllim qrupu üçün fənn açır, PDF material yükləyir və sərbəst iş tapşırığı verir;
/// tələbə materialı endirir və son tarixə qədər öz işini göndərir.
///
/// İcazə hər əməliyyatda yenidən yoxlanılır: müəllim yalnız öz fənninə, tələbə isə yalnız öz qrupunun
/// fənninə və öz işinə çata bilir. Fayl adları anbarda saxlanılmır — orada təsadüfi ad durur.
/// </summary>
public class CloudService : ICloudService
{
    private const string CourseNotFound = "Fənn tapılmadı.";
    private const string NoAccess = "Bu fənn sizin deyil.";
    private const string Closed = "Son tarix keçib — iş qəbul olunmur.";

    private readonly AppDbContext _db;
    private readonly IFileStorage _storage;
    private readonly IAuditService _audit;
    private readonly INotificationService _notifications;
    private readonly ILogger<CloudService> _logger;

    public CloudService(AppDbContext db, IFileStorage storage, IAuditService audit, INotificationService notifications, ILogger<CloudService> logger)
    {
        _db = db;
        _storage = storage;
        _audit = audit;
        _notifications = notifications;
        _logger = logger;
    }

    // --- Siyahılar ---------------------------------------------------------

    public async Task<List<CourseDto>> GetTeacherCoursesAsync(Guid teacherId, CancellationToken ct = default)
    {
        var courses = await CourseQuery()
            .Where(c => c.TeacherId == teacherId)
            .ToListAsync(ct);

        foreach (var course in courses)
        {
            course.PendingCount = await _db.Submissions
                .CountAsync(s => s.Assignment!.CourseId == course.Id && !s.IsReviewed, ct);
        }

        return courses;
    }

    public async Task<List<CourseDto>> GetStudentCoursesAsync(Guid studentId, CancellationToken ct = default)
    {
        // Təsdiq gözləyən hesab qrupun buludunu görmür (qrupu qeydiyyatda özü seçib, hələ yoxlanmayıb).
        var groupId = await _db.Users
            .Where(u => u.Id == studentId && u.Approval == AccountApproval.Approved)
            .Select(u => u.GroupId)
            .FirstOrDefaultAsync(ct);
        if (groupId is null)
            return new List<CourseDto>();

        var courses = await CourseQuery()
            .Where(c => c.GroupId == groupId)
            .ToListAsync(ct);

        var now = DateTime.UtcNow;
        foreach (var course in courses)
        {
            // Tələbə üçün «gözləyən» = son tarixi keçməmiş, hələ iş göndərilməmiş tapşırıqlar.
            course.PendingCount = await _db.Assignments
                .CountAsync(a => a.CourseId == course.Id && a.DueAt > now &&
                                 !a.Submissions.Any(s => s.StudentId == studentId), ct);
        }

        return courses;
    }

    private IQueryable<CourseDto> CourseQuery() =>
        _db.Courses
            .AsNoTracking()
            .OrderBy(c => c.Group!.Code).ThenBy(c => c.Subject)
            .Select(c => new CourseDto
            {
                Id = c.Id,
                Subject = c.Subject,
                GroupId = c.GroupId,
                GroupCode = c.Group!.Code,
                FacultyName = c.Group!.Faculty!.Name,
                TeacherId = c.TeacherId,
                TeacherName = c.Teacher!.FullName,
                MaterialCount = c.Materials.Count,
                AssignmentCount = c.Assignments.Count,
                CreatedAt = c.CreatedAt
            });

    public async Task<ServiceResult<CourseDetailDto>> GetCourseAsync(Guid userId, int courseId, CancellationToken ct = default)
    {
        var course = await _db.Courses
            .AsNoTracking()
            .Include(c => c.Group)!.ThenInclude(g => g!.Faculty)
            .Include(c => c.Teacher)
            .FirstOrDefaultAsync(c => c.Id == courseId, ct);

        if (course is null)
            return ServiceResult<CourseDetailDto>.NotFound(CourseNotFound);

        var isTeacher = course.TeacherId == userId;
        if (!isTeacher && !await IsGroupMemberAsync(userId, course.GroupId, ct))
            return ServiceResult<CourseDetailDto>.NotFound(CourseNotFound);

        var materials = await _db.CourseMaterials
            .AsNoTracking()
            .Where(m => m.CourseId == courseId)
            .OrderByDescending(m => m.CreatedAt)
            .Select(m => new MaterialDto
            {
                Id = m.Id,
                CourseId = m.CourseId,
                Title = m.Title,
                FileName = m.FileName,
                SizeBytes = m.SizeBytes,
                CreatedAt = m.CreatedAt
            })
            .ToListAsync(ct);

        // Fənnin sabit sahələri sorğuya parametr kimi getsin (EF yüklənmiş entity-ni tərcümə edə bilmir).
        var subject = course.Subject;
        var groupCode = course.Group!.Code;
        var teacherName = course.Teacher!.FullName;

        var assignments = await _db.Assignments
            .AsNoTracking()
            .Where(a => a.CourseId == courseId)
            .OrderByDescending(a => a.DueAt)
            .Select(a => new AssignmentDto
            {
                Id = a.Id,
                CourseId = a.CourseId,
                Subject = subject,
                GroupCode = groupCode,
                TeacherName = teacherName,
                Title = a.Title,
                Description = a.Description,
                DueAt = a.DueAt,
                CreatedAt = a.CreatedAt,
                SubmissionCount = a.Submissions.Count,
                ReviewedCount = a.Submissions.Count(s => s.IsReviewed)
            })
            .ToListAsync(ct);

        if (!isTeacher)
        {
            // Tələbənin öz işi ayrıca sorğu ilə gəlir: hər tapşırıq üçün korrelyasiyalı alt-sorğu SQLite-da
            // APPLY tələb edir və tərcümə olunmur.
            var mine = await _db.Submissions
                .AsNoTracking()
                .Where(s => s.StudentId == userId && s.Assignment!.CourseId == courseId)
                .Select(s => new SubmissionDto
                {
                    Id = s.Id,
                    AssignmentId = s.AssignmentId,
                    StudentId = s.StudentId,
                    FileName = s.FileName,
                    SizeBytes = s.SizeBytes,
                    Note = s.Note,
                    CreatedAt = s.CreatedAt,
                    IsReviewed = s.IsReviewed,
                    Score = s.Score,
                    Feedback = s.Feedback,
                    ReviewedAt = s.ReviewedAt
                })
                .ToListAsync(ct);

            foreach (var assignment in assignments)
            {
                assignment.MySubmission = mine.FirstOrDefault(s => s.AssignmentId == assignment.Id);
                if (assignment.MySubmission is not null)
                    assignment.MySubmission.AssignmentTitle = assignment.Title;
            }
        }

        return ServiceResult<CourseDetailDto>.Ok(new CourseDetailDto
        {
            Course = new CourseDto
            {
                Id = course.Id,
                Subject = subject,
                GroupId = course.GroupId,
                GroupCode = groupCode,
                FacultyName = course.Group!.Faculty!.Name,
                TeacherId = course.TeacherId,
                TeacherName = teacherName,
                MaterialCount = materials.Count,
                AssignmentCount = assignments.Count,
                CreatedAt = course.CreatedAt
            },
            Materials = materials,
            Assignments = assignments
        });
    }

    // --- Fənn --------------------------------------------------------------

    public async Task<ServiceResult<CourseDto>> CreateCourseAsync(Guid teacherId, CreateCourseRequest request, CancellationToken ct = default)
    {
        var subject = (request.Subject ?? string.Empty).Trim();
        if (subject.Length < 3)
            return ServiceResult<CourseDto>.Invalid("Fənnin adı ən azı 3 simvol olmalıdır.");

        if (!await _db.Groups.AnyAsync(g => g.Id == request.GroupId, ct))
            return ServiceResult<CourseDto>.Invalid("Qrup tapılmadı.");

        // Təkrar yoxlaması yaddaşda: SQLite-ın lower()-i Azərbaycan hərflərini tanımır.
        var existing = await _db.Courses
            .Where(c => c.TeacherId == teacherId && c.GroupId == request.GroupId)
            .Select(c => c.Subject)
            .ToListAsync(ct);
        if (existing.Any(s => string.Equals(s, subject, StringComparison.OrdinalIgnoreCase)))
            return ServiceResult<CourseDto>.Invalid($"Bu qrupda «{subject}» fənniniz artıq var.");

        var course = new Course { TeacherId = teacherId, GroupId = request.GroupId, Subject = subject };
        _db.Courses.Add(course);
        await _db.SaveChangesAsync(ct);

        var dto = await CourseQuery().FirstAsync(c => c.Id == course.Id, ct);
        await _audit.LogAsync(AuditActions.CourseCreated, "Course", course.Id.ToString(), $"{dto.GroupCode} · {subject}", ct);
        return ServiceResult<CourseDto>.Ok(dto);
    }

    public async Task<ServiceResult<bool>> DeleteCourseAsync(Guid teacherId, int courseId, CancellationToken ct = default)
    {
        var course = await _db.Courses.FirstOrDefaultAsync(c => c.Id == courseId, ct);
        if (course is null)
            return ServiceResult<bool>.NotFound(CourseNotFound);
        if (course.TeacherId != teacherId)
            return ServiceResult<bool>.Forbidden(NoAccess);

        _db.Courses.Remove(course);
        await _db.SaveChangesAsync(ct);

        // Fayllar bazadan sonra silinir: silinmə uğursuz olsa, qeydsiz fayl qalır, amma əksi (qeydsiz sənəd) olmur.
        await SafeDeletePrefixAsync(StoragePaths.Course(courseId), ct);

        await _audit.LogAsync(AuditActions.CourseDeleted, "Course", courseId.ToString(), course.Subject, ct);
        return ServiceResult<bool>.Ok(true);
    }

    // --- Materiallar -------------------------------------------------------

    public async Task<ServiceResult<MaterialDto>> AddMaterialAsync(Guid teacherId, int courseId, string? title, UploadPayload file, CancellationToken ct = default)
    {
        var course = await _db.Courses.AsNoTracking().FirstOrDefaultAsync(c => c.Id == courseId, ct);
        if (course is null)
            return ServiceResult<MaterialDto>.NotFound(CourseNotFound);
        if (course.TeacherId != teacherId)
            return ServiceResult<MaterialDto>.Forbidden(NoAccess);

        var check = await ValidateAsync(file, CloudLimits.MaterialExtensions, CloudLimits.MaterialMaxBytes, ct);
        if (!check.Succeeded)
            return ServiceResult<MaterialDto>.Invalid(check.Error!);

        var heading = string.IsNullOrWhiteSpace(title)
            ? Path.GetFileNameWithoutExtension(check.FileName)
            : title.Trim();
        if (heading.Length > 150)
            heading = heading[..150];

        var path = StoragePaths.Material(courseId, check.Extension);
        await _storage.SaveAsync(path, file.Content, check.ContentType, ct);

        var material = new CourseMaterial
        {
            CourseId = courseId,
            Title = heading,
            StoragePath = path,
            FileName = check.FileName,
            ContentType = check.ContentType,
            SizeBytes = file.Length,
            UploadedById = teacherId
        };

        try
        {
            _db.CourseMaterials.Add(material);
            await _db.SaveChangesAsync(ct);
        }
        catch
        {
            // Qeyd yazılmadısa faylın anbarda qalmasının mənası yoxdur.
            await SafeDeleteAsync(path, ct);
            throw;
        }

        await _audit.LogAsync(AuditActions.MaterialUploaded, "CourseMaterial", material.Id.ToString(),
            $"{course.Subject} · {material.FileName}", ct);

        await _notifications.NotifyAsync(await _notifications.GroupStudentsAsync(course.GroupId, ct), new NotificationMessage(
            NotificationTypes.Material,
            "Yeni dərs materialı",
            $"«{course.Subject}»: {material.Title}",
            "/cloud",
            "Materiala bax",
            new[] { $"<strong>{EmailTemplate.Encode(course.Subject)}</strong> fənninə yeni material yükləndi: «{EmailTemplate.Encode(material.Title)}»." }),
            NotificationEmail.IfEnabled, ct);

        return ServiceResult<MaterialDto>.Ok(new MaterialDto
        {
            Id = material.Id,
            CourseId = courseId,
            Title = material.Title,
            FileName = material.FileName,
            SizeBytes = material.SizeBytes,
            CreatedAt = material.CreatedAt
        });
    }

    public async Task<ServiceResult<bool>> DeleteMaterialAsync(Guid teacherId, int materialId, CancellationToken ct = default)
    {
        var material = await _db.CourseMaterials.Include(m => m.Course).FirstOrDefaultAsync(m => m.Id == materialId, ct);
        if (material is null)
            return ServiceResult<bool>.NotFound("Material tapılmadı.");
        if (material.Course!.TeacherId != teacherId)
            return ServiceResult<bool>.Forbidden(NoAccess);

        _db.CourseMaterials.Remove(material);
        await _db.SaveChangesAsync(ct);
        await SafeDeleteAsync(material.StoragePath, ct);

        await _audit.LogAsync(AuditActions.MaterialDeleted, "CourseMaterial", materialId.ToString(), material.FileName, ct);
        return ServiceResult<bool>.Ok(true);
    }

    // --- Sərbəst iş tapşırıqları -------------------------------------------

    public async Task<ServiceResult<AssignmentDto>> CreateAssignmentAsync(Guid teacherId, int courseId, CreateAssignmentRequest request, CancellationToken ct = default)
    {
        var course = await _db.Courses
            .AsNoTracking()
            .Include(c => c.Group)
            .Include(c => c.Teacher)
            .FirstOrDefaultAsync(c => c.Id == courseId, ct);

        if (course is null)
            return ServiceResult<AssignmentDto>.NotFound(CourseNotFound);
        if (course.TeacherId != teacherId)
            return ServiceResult<AssignmentDto>.Forbidden(NoAccess);

        var title = (request.Title ?? string.Empty).Trim();
        if (title.Length < 3)
            return ServiceResult<AssignmentDto>.Invalid("Başlıq ən azı 3 simvol olmalıdır.");

        if (request.DueAt is not { } dueAt)
            return ServiceResult<AssignmentDto>.Invalid("Son tarix vacibdir.");

        var dueUtc = dueAt.Kind == DateTimeKind.Utc ? dueAt : dueAt.ToUniversalTime();
        if (dueUtc <= DateTime.UtcNow)
            return ServiceResult<AssignmentDto>.Invalid("Son tarix gələcəkdə olmalıdır.");

        var assignment = new Assignment
        {
            CourseId = courseId,
            Title = title,
            Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim(),
            DueAt = dueUtc
        };

        _db.Assignments.Add(assignment);
        await _db.SaveChangesAsync(ct);

        await _audit.LogAsync(AuditActions.AssignmentCreated, "Assignment", assignment.Id.ToString(),
            $"{course.Subject} · {title}", ct);

        var due = Notifications.DeadlineReminders.FormatBaku(assignment.DueAt);
        await _notifications.NotifyAsync(await _notifications.GroupStudentsAsync(course.GroupId, ct), new NotificationMessage(
            NotificationTypes.Assignment,
            "Yeni sərbəst iş",
            $"«{course.Subject}»: {title} — son tarix {due}",
            "/cloud",
            "Tapşırığa bax",
            new[]
            {
                $"<strong>{EmailTemplate.Encode(course.Teacher!.FullName)}</strong> «{EmailTemplate.Encode(course.Subject)}» fənnindən yeni sərbəst iş verdi: <strong>{EmailTemplate.Encode(title)}</strong>.",
                $"Son tarix: <strong>{due}</strong> (Bakı vaxtı). İşi portalın «Bulud» bölməsindən göndərin."
            }), NotificationEmail.IfEnabled, ct);

        return ServiceResult<AssignmentDto>.Ok(new AssignmentDto
        {
            Id = assignment.Id,
            CourseId = courseId,
            Subject = course.Subject,
            GroupCode = course.Group!.Code,
            TeacherName = course.Teacher!.FullName,
            Title = assignment.Title,
            Description = assignment.Description,
            DueAt = assignment.DueAt,
            CreatedAt = assignment.CreatedAt
        });
    }

    public async Task<ServiceResult<bool>> DeleteAssignmentAsync(Guid teacherId, int assignmentId, CancellationToken ct = default)
    {
        var assignment = await _db.Assignments.Include(a => a.Course).FirstOrDefaultAsync(a => a.Id == assignmentId, ct);
        if (assignment is null)
            return ServiceResult<bool>.NotFound("Tapşırıq tapılmadı.");
        if (assignment.Course!.TeacherId != teacherId)
            return ServiceResult<bool>.Forbidden(NoAccess);

        var courseId = assignment.CourseId;
        _db.Assignments.Remove(assignment);
        await _db.SaveChangesAsync(ct);

        // Tapşırıqla birlikdə ona göndərilmiş bütün işlər də gedir.
        await SafeDeletePrefixAsync(StoragePaths.AssignmentFolder(courseId, assignmentId), ct);

        await _audit.LogAsync(AuditActions.AssignmentDeleted, "Assignment", assignmentId.ToString(), assignment.Title, ct);
        return ServiceResult<bool>.Ok(true);
    }

    public async Task<ServiceResult<List<SubmissionDto>>> GetSubmissionsAsync(Guid teacherId, int assignmentId, CancellationToken ct = default)
    {
        var assignment = await _db.Assignments.AsNoTracking().Include(a => a.Course).FirstOrDefaultAsync(a => a.Id == assignmentId, ct);
        if (assignment is null)
            return ServiceResult<List<SubmissionDto>>.NotFound("Tapşırıq tapılmadı.");
        if (assignment.Course!.TeacherId != teacherId)
            return ServiceResult<List<SubmissionDto>>.Forbidden(NoAccess);

        var title = assignment.Title;
        var submissions = await _db.Submissions
            .AsNoTracking()
            .Where(s => s.AssignmentId == assignmentId)
            .OrderBy(s => s.IsReviewed).ThenByDescending(s => s.CreatedAt)
            .Select(s => new SubmissionDto
            {
                Id = s.Id,
                AssignmentId = s.AssignmentId,
                AssignmentTitle = title,
                StudentId = s.StudentId,
                StudentName = s.Student!.FullName,
                FileName = s.FileName,
                SizeBytes = s.SizeBytes,
                Note = s.Note,
                CreatedAt = s.CreatedAt,
                IsReviewed = s.IsReviewed,
                Score = s.Score,
                Feedback = s.Feedback,
                ReviewedAt = s.ReviewedAt
            })
            .ToListAsync(ct);

        return ServiceResult<List<SubmissionDto>>.Ok(submissions);
    }

    // --- Tələbənin işi -----------------------------------------------------

    public async Task<ServiceResult<SubmissionDto>> SubmitAsync(Guid studentId, int assignmentId, string? note, UploadPayload file, CancellationToken ct = default)
    {
        var assignment = await _db.Assignments.AsNoTracking().Include(a => a.Course).FirstOrDefaultAsync(a => a.Id == assignmentId, ct);
        if (assignment is null)
            return ServiceResult<SubmissionDto>.NotFound("Tapşırıq tapılmadı.");

        if (!await IsGroupMemberAsync(studentId, assignment.Course!.GroupId, ct))
            return ServiceResult<SubmissionDto>.NotFound("Tapşırıq tapılmadı.");

        if (DateTime.UtcNow > assignment.DueAt)
            return ServiceResult<SubmissionDto>.Invalid(Closed);

        var existing = await _db.Submissions.FirstOrDefaultAsync(s => s.AssignmentId == assignmentId && s.StudentId == studentId, ct);
        if (existing is { IsReviewed: true })
            return ServiceResult<SubmissionDto>.Invalid("İşiniz artıq yoxlanılıb — yenisini göndərmək olmur.");

        var check = await ValidateAsync(file, CloudLimits.SubmissionExtensions, CloudLimits.SubmissionMaxBytes, ct);
        if (!check.Succeeded)
            return ServiceResult<SubmissionDto>.Invalid(check.Error!);

        var path = StoragePaths.Submission(assignment.CourseId, assignmentId, check.Extension);
        await _storage.SaveAsync(path, file.Content, check.ContentType, ct);

        var previousPath = existing?.StoragePath;
        var submission = existing ?? new Submission { AssignmentId = assignmentId, StudentId = studentId };
        submission.StoragePath = path;
        submission.FileName = check.FileName;
        submission.ContentType = check.ContentType;
        submission.SizeBytes = file.Length;
        submission.Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        submission.CreatedAt = DateTime.UtcNow;

        try
        {
            if (existing is null)
                _db.Submissions.Add(submission);
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException) when (existing is null)
        {
            // (AssignmentId, StudentId) unikaldır: iki sorğu eyni anda gəlibsə (məs. düymə iki dəfə basılıb),
            // ikincisi burada dayanır — 500 əvəzinə aydın mesaj qaytarılır.
            _db.Entry(submission).State = EntityState.Detached;
            await SafeDeleteAsync(path, ct);
            return ServiceResult<SubmissionDto>.Invalid("İşiniz eyni anda göndərilib — səhifəni yeniləyib yoxlayın.");
        }
        catch
        {
            await SafeDeleteAsync(path, ct);
            throw;
        }

        // Yeni fayl yazıldıqdan sonra köhnəsi gedir: ara mərhələdə tələbənin işi heç vaxt itmir.
        if (!string.IsNullOrEmpty(previousPath) && previousPath != path)
            await SafeDeleteAsync(previousPath, ct);

        var name = await _db.Users.Where(u => u.Id == studentId).Select(u => u.FullName).FirstOrDefaultAsync(ct);

        // Müəllimə yalnız saytda: hər göndərişə məktub çox olardı.
        await _notifications.NotifyAsync(new[] { assignment.Course.TeacherId }, new NotificationMessage(
            NotificationTypes.Submission,
            existing is null ? "Yeni sərbəst iş göndərildi" : "Sərbəst iş yeniləndi",
            $"{name}: «{assignment.Title}»",
            "/cloud"), NotificationEmail.None, ct);

        return ServiceResult<SubmissionDto>.Ok(new SubmissionDto
        {
            Id = submission.Id,
            AssignmentId = assignmentId,
            AssignmentTitle = assignment.Title,
            StudentId = studentId,
            StudentName = name ?? string.Empty,
            FileName = submission.FileName,
            SizeBytes = submission.SizeBytes,
            Note = submission.Note,
            CreatedAt = submission.CreatedAt
        });
    }

    public async Task<ServiceResult<bool>> WithdrawSubmissionAsync(Guid studentId, int submissionId, CancellationToken ct = default)
    {
        var submission = await _db.Submissions.Include(s => s.Assignment).FirstOrDefaultAsync(s => s.Id == submissionId, ct);
        if (submission is null)
            return ServiceResult<bool>.NotFound("İş tapılmadı.");
        if (submission.StudentId != studentId)
            return ServiceResult<bool>.Forbidden("Bu iş sizin deyil.");
        if (submission.IsReviewed)
            return ServiceResult<bool>.Invalid("Yoxlanılmış işi geri götürmək olmur.");
        if (DateTime.UtcNow > submission.Assignment!.DueAt)
            return ServiceResult<bool>.Invalid(Closed);

        _db.Submissions.Remove(submission);
        await _db.SaveChangesAsync(ct);
        await SafeDeleteAsync(submission.StoragePath, ct);

        return ServiceResult<bool>.Ok(true);
    }

    public async Task<ServiceResult<SubmissionDto>> ReviewSubmissionAsync(Guid teacherId, int submissionId, ReviewSubmissionRequest request, CancellationToken ct = default)
    {
        var submission = await _db.Submissions
            .Include(s => s.Assignment)!.ThenInclude(a => a!.Course)
            .Include(s => s.Student)
            .FirstOrDefaultAsync(s => s.Id == submissionId, ct);

        if (submission is null)
            return ServiceResult<SubmissionDto>.NotFound("İş tapılmadı.");
        if (submission.Assignment!.Course!.TeacherId != teacherId)
            return ServiceResult<SubmissionDto>.Forbidden(NoAccess);
        if (request.Score is { } score && (score < 0 || score > 10))
            return ServiceResult<SubmissionDto>.Invalid("Bal 0–10 aralığında olmalıdır.");

        submission.IsReviewed = true;
        submission.Score = request.Score;
        submission.Feedback = string.IsNullOrWhiteSpace(request.Feedback) ? null : request.Feedback.Trim();
        submission.ReviewedAt = DateTime.UtcNow;
        submission.ReviewedById = teacherId;
        await _db.SaveChangesAsync(ct);

        await _audit.LogAsync(AuditActions.SubmissionReviewed, "Submission", submissionId.ToString(),
            $"{submission.Assignment.Title} · {submission.Student!.FullName}" +
            (submission.Score is { } value ? $" · {value} bal" : string.Empty), ct);

        var scoreText = submission.Score is { } points ? $"{points}/10 bal" : "bal qoyulmayıb";
        var paragraphs = new List<string>
        {
            $"«{EmailTemplate.Encode(submission.Assignment.Course!.Subject)}» fənnindən «{EmailTemplate.Encode(submission.Assignment.Title)}» sərbəst işiniz yoxlanıldı: <strong>{scoreText}</strong>."
        };
        if (submission.Feedback is not null)
            paragraphs.Add($"Müəllimin rəyi: «{EmailTemplate.Encode(submission.Feedback)}»");

        await _notifications.NotifyAsync(new[] { submission.StudentId }, new NotificationMessage(
            NotificationTypes.Grade,
            "Sərbəst işiniz yoxlanıldı",
            $"«{submission.Assignment.Title}» — {scoreText}",
            "/cloud",
            "Nəticəyə bax",
            paragraphs), NotificationEmail.IfEnabled, ct);

        return ServiceResult<SubmissionDto>.Ok(new SubmissionDto
        {
            Id = submission.Id,
            AssignmentId = submission.AssignmentId,
            AssignmentTitle = submission.Assignment.Title,
            StudentId = submission.StudentId,
            StudentName = submission.Student.FullName,
            FileName = submission.FileName,
            SizeBytes = submission.SizeBytes,
            Note = submission.Note,
            CreatedAt = submission.CreatedAt,
            IsReviewed = true,
            Score = submission.Score,
            Feedback = submission.Feedback,
            ReviewedAt = submission.ReviewedAt
        });
    }

    // --- Yükləmə -----------------------------------------------------------

    public async Task<ServiceResult<FileDownload>> OpenMaterialAsync(Guid userId, int materialId, CancellationToken ct = default)
    {
        var material = await _db.CourseMaterials
            .AsNoTracking()
            .Include(m => m.Course)
            .FirstOrDefaultAsync(m => m.Id == materialId, ct);

        if (material is null)
            return ServiceResult<FileDownload>.NotFound("Material tapılmadı.");

        var course = material.Course!;
        if (course.TeacherId != userId && !await IsGroupMemberAsync(userId, course.GroupId, ct))
            return ServiceResult<FileDownload>.NotFound("Material tapılmadı.");

        return await OpenAsync(material.StoragePath, material.FileName, material.ContentType, material.SizeBytes, ct);
    }

    public async Task<ServiceResult<FileDownload>> OpenSubmissionAsync(Guid userId, int submissionId, CancellationToken ct = default)
    {
        var submission = await _db.Submissions
            .AsNoTracking()
            .Include(s => s.Assignment)!.ThenInclude(a => a!.Course)
            .FirstOrDefaultAsync(s => s.Id == submissionId, ct);

        if (submission is null)
            return ServiceResult<FileDownload>.NotFound("İş tapılmadı.");

        // Sərbəst işi yalnız sahibi və fənnin müəllimi görür — qrup yoldaşları da görmür.
        if (submission.StudentId != userId && submission.Assignment!.Course!.TeacherId != userId)
            return ServiceResult<FileDownload>.NotFound("İş tapılmadı.");

        return await OpenAsync(submission.StoragePath, submission.FileName, submission.ContentType, submission.SizeBytes, ct);
    }

    private async Task<ServiceResult<FileDownload>> OpenAsync(string path, string fileName, string contentType, long size, CancellationToken ct)
    {
        try
        {
            var stream = await _storage.OpenReadAsync(path, ct);
            return ServiceResult<FileDownload>.Ok(new FileDownload(stream, fileName, contentType, size));
        }
        catch (FileNotFoundException)
        {
            _logger.LogWarning("Bulud faylı anbarda yoxdur: {Path}", path);
            return ServiceResult<FileDownload>.NotFound("Fayl anbarda tapılmadı.");
        }
    }

    // --- Redaktə -----------------------------------------------------------

    public async Task<ServiceResult<CourseDto>> UpdateCourseAsync(Guid teacherId, int courseId, UpdateCourseRequest request, CancellationToken ct = default)
    {
        var course = await _db.Courses.FirstOrDefaultAsync(c => c.Id == courseId, ct);
        if (course is null)
            return ServiceResult<CourseDto>.NotFound(CourseNotFound);
        if (course.TeacherId != teacherId)
            return ServiceResult<CourseDto>.Forbidden(NoAccess);

        var subject = request.Subject.Trim();
        if (subject.Length < 3)
            return ServiceResult<CourseDto>.Invalid("Fənnin adı ən azı 3 simvol olmalıdır.");

        // (müəllim, qrup, fənn) unikaldır — eyni qrupda eyni adlı ikinci fənn olmasın.
        var others = await _db.Courses
            .Where(c => c.TeacherId == teacherId && c.GroupId == course.GroupId && c.Id != courseId)
            .Select(c => c.Subject)
            .ToListAsync(ct);
        if (others.Any(s => string.Equals(s, subject, StringComparison.OrdinalIgnoreCase)))
            return ServiceResult<CourseDto>.Invalid("Bu qrupda həmin adda fənniniz artıq var.");

        var before = course.Subject;
        course.Subject = subject;
        await _db.SaveChangesAsync(ct);

        await _audit.LogAsync(AuditActions.CourseUpdated, "Course", courseId.ToString(), $"{before} → {subject}", ct);
        return ServiceResult<CourseDto>.Ok((await CourseQuery().FirstAsync(c => c.Id == courseId, ct)));
    }

    public async Task<ServiceResult<MaterialDto>> UpdateMaterialAsync(Guid teacherId, int materialId, UpdateMaterialRequest request, CancellationToken ct = default)
    {
        var material = await _db.CourseMaterials.Include(m => m.Course).FirstOrDefaultAsync(m => m.Id == materialId, ct);
        if (material is null)
            return ServiceResult<MaterialDto>.NotFound("Material tapılmadı.");
        if (material.Course!.TeacherId != teacherId)
            return ServiceResult<MaterialDto>.Forbidden(NoAccess);

        var title = request.Title.Trim();
        if (title.Length < 2)
            return ServiceResult<MaterialDto>.Invalid("Başlıq ən azı 2 simvol olmalıdır.");

        material.Title = title.Length > 150 ? title[..150] : title;
        await _db.SaveChangesAsync(ct);

        return ServiceResult<MaterialDto>.Ok(new MaterialDto
        {
            Id = material.Id,
            CourseId = material.CourseId,
            Title = material.Title,
            FileName = material.FileName,
            SizeBytes = material.SizeBytes,
            CreatedAt = material.CreatedAt
        });
    }

    /// <summary>
    /// Başlıq, izah və son tarix dəyişir. Son tarix gələcəkdə olmalıdır — keçmiş tapşırığı uzatmaq da olur
    /// (tələbələr yenidən göndərə bilir, yoxlanmış işlər isə dəyişmir). Tarix dəyişəndə tələbələrə bildiriş gedir
    /// və «24 saat qaldı» xatırlatması yeni tarix üçün yenidən işləyir.
    /// </summary>
    public async Task<ServiceResult<AssignmentDto>> UpdateAssignmentAsync(Guid teacherId, int assignmentId, CreateAssignmentRequest request, CancellationToken ct = default)
    {
        var assignment = await _db.Assignments
            .Include(a => a.Course)!.ThenInclude(c => c!.Group)
            .Include(a => a.Course)!.ThenInclude(c => c!.Teacher)
            .FirstOrDefaultAsync(a => a.Id == assignmentId, ct);
        if (assignment is null)
            return ServiceResult<AssignmentDto>.NotFound("Tapşırıq tapılmadı.");
        var course = assignment.Course!;
        if (course.TeacherId != teacherId)
            return ServiceResult<AssignmentDto>.Forbidden(NoAccess);

        var title = (request.Title ?? string.Empty).Trim();
        if (title.Length < 3)
            return ServiceResult<AssignmentDto>.Invalid("Başlıq ən azı 3 simvol olmalıdır.");
        if (request.DueAt is not { } dueAt)
            return ServiceResult<AssignmentDto>.Invalid("Son tarix vacibdir.");

        var dueUtc = dueAt.Kind == DateTimeKind.Utc ? dueAt : dueAt.ToUniversalTime();
        var dueChanged = Math.Abs((dueUtc - assignment.DueAt).TotalMinutes) >= 1;
        if (dueChanged && dueUtc <= DateTime.UtcNow)
            return ServiceResult<AssignmentDto>.Invalid("Yeni son tarix gələcəkdə olmalıdır.");

        var previousDue = assignment.DueAt;
        assignment.Title = title;
        assignment.Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();
        if (dueChanged)
        {
            assignment.DueAt = dueUtc;
            assignment.ReminderSentAt = null;
        }
        await _db.SaveChangesAsync(ct);

        var dueText = Notifications.DeadlineReminders.FormatBaku(assignment.DueAt);
        await _audit.LogAsync(AuditActions.AssignmentUpdated, "Assignment", assignmentId.ToString(),
            dueChanged
                ? $"{course.Subject} · {title} · son tarix {Notifications.DeadlineReminders.FormatBaku(previousDue)} → {dueText}"
                : $"{course.Subject} · {title}", ct);

        if (dueChanged)
        {
            var extended = assignment.DueAt > previousDue;
            await _notifications.NotifyAsync(await _notifications.GroupStudentsAsync(course.GroupId, ct), new NotificationMessage(
                NotificationTypes.Deadline,
                extended ? "Son tarix uzadıldı" : "Son tarix dəyişdi",
                $"«{course.Subject}»: {title} — yeni son tarix {dueText}",
                "/cloud",
                "Tapşırığa bax",
                new[]
                {
                    $"«{EmailTemplate.Encode(course.Subject)}» fənnindən «{EmailTemplate.Encode(title)}» sərbəst işinin son tarixi dəyişdi.",
                    $"Yeni son tarix: <strong>{dueText}</strong> (Bakı vaxtı)."
                }), NotificationEmail.IfEnabled, ct);
        }

        return ServiceResult<AssignmentDto>.Ok(new AssignmentDto
        {
            Id = assignment.Id,
            CourseId = assignment.CourseId,
            Subject = course.Subject,
            GroupCode = course.Group!.Code,
            TeacherName = course.Teacher!.FullName,
            Title = assignment.Title,
            Description = assignment.Description,
            DueAt = assignment.DueAt,
            CreatedAt = assignment.CreatedAt,
            SubmissionCount = await _db.Submissions.CountAsync(s => s.AssignmentId == assignmentId, ct),
            ReviewedCount = await _db.Submissions.CountAsync(s => s.AssignmentId == assignmentId && s.IsReviewed, ct)
        });
    }

    // --- Köməkçilər --------------------------------------------------------

    private Task<bool> IsGroupMemberAsync(Guid userId, int groupId, CancellationToken ct) =>
        _db.Users.AnyAsync(u => u.Id == userId && u.GroupId == groupId && u.Approval == AccountApproval.Approved, ct);

    private static async Task<UploadCheck> ValidateAsync(UploadPayload file, IReadOnlyList<string> extensions, long maxBytes, CancellationToken ct)
    {
        var head = new byte[UploadRules.SignatureLength];
        var read = await file.Content.ReadAtLeastAsync(head, head.Length, throwOnEndOfStream: false, ct);
        if (file.Content.CanSeek)
            file.Content.Position = 0;

        return UploadRules.Validate(file.FileName, file.Length, head.AsSpan(0, read), extensions, maxBytes);
    }

    private async Task SafeDeleteAsync(string path, CancellationToken ct)
    {
        try
        {
            await _storage.DeleteAsync(path, ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Bulud faylı silinmədi: {Path}", path);
        }
    }

    private async Task SafeDeletePrefixAsync(string prefix, CancellationToken ct)
    {
        try
        {
            await _storage.DeletePrefixAsync(prefix, ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Bulud qovluğu silinmədi: {Prefix}", prefix);
        }
    }
}
