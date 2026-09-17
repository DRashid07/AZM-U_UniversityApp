using Azmiu.Api.Audit;
using Azmiu.Api.Auth;
using Azmiu.Api.Common;
using Azmiu.Api.Data;
using Azmiu.Api.Email;
using Azmiu.Api.Entities;
using Azmiu.Api.Outbox;
using Azmiu.Shared.Dtos.Admin;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Azmiu.Api.Admin;

public interface ITeacherAdminService
{
    Task<List<TeacherDto>> GetTeachersAsync(CancellationToken ct = default);

    Task<ServiceResult<TeacherDto>> CreateTeacherAsync(CreateTeacherRequest request, CancellationToken ct = default);

    Task<ServiceResult<bool>> ResendInviteAsync(Guid teacherId, CancellationToken ct = default);

    Task<ServiceResult<bool>> DeleteTeacherAsync(Guid teacherId, CancellationToken ct = default);
}

/// <summary>
/// Müəllim hesabları yalnız admin tərəfindən yaradılır: qeydiyyat forması həmişə tələbə hesabı açır.
/// Şifrəni admin bilmir — hesab şifrəsiz yaradılır və müəllim «şifrəni unutdum» axını ilə özü təyin edir.
/// </summary>
public class TeacherAdminService : ITeacherAdminService
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly AppDbContext _db;
    private readonly IOutboxWriter _outbox;
    private readonly IAuditService _audit;
    private readonly string _webBaseUrl;

    public TeacherAdminService(
        UserManager<ApplicationUser> userManager,
        AppDbContext db,
        IOutboxWriter outbox,
        IAuditService audit,
        IConfiguration configuration)
    {
        _userManager = userManager;
        _db = db;
        _outbox = outbox;
        _audit = audit;
        _webBaseUrl = (configuration["Web:BaseUrl"] ?? string.Empty).TrimEnd('/');
    }

    public async Task<List<TeacherDto>> GetTeachersAsync(CancellationToken ct = default)
    {
        var teachers = await _userManager.GetUsersInRoleAsync(Roles.Teacher);
        var ids = teachers.Select(t => t.Id).ToList();

        var courseCounts = await _db.Courses
            .Where(c => ids.Contains(c.TeacherId))
            .GroupBy(c => c.TeacherId)
            .Select(g => new { TeacherId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.TeacherId, x => x.Count, ct);

        return teachers
            .OrderBy(t => t.FullName)
            .Select(t => new TeacherDto
            {
                Id = t.Id,
                FullName = t.FullName,
                Email = t.Email ?? string.Empty,
                CreatedAt = t.CreatedAt,
                HasPassword = t.PasswordHash is not null,
                CourseCount = courseCounts.TryGetValue(t.Id, out var count) ? count : 0
            })
            .ToList();
    }

    public async Task<ServiceResult<TeacherDto>> CreateTeacherAsync(CreateTeacherRequest request, CancellationToken ct = default)
    {
        var fullName = (request.FullName ?? string.Empty).Trim();
        var email = (request.Email ?? string.Empty).Trim();

        if (fullName.Length < 3)
            return ServiceResult<TeacherDto>.Invalid("Ad ən azı 3 simvol olmalıdır.");
        if (email.Length == 0)
            return ServiceResult<TeacherDto>.Invalid("E-poçt vacibdir.");

        if (await _userManager.FindByEmailAsync(email) is not null)
            return ServiceResult<TeacherDto>.Invalid("Bu e-poçt ilə hesab artıq var.");

        var teacher = new ApplicationUser
        {
            UserName = email,
            Email = email,
            // Hesabı admin yaradır, ünvan isə universitetindir — təsdiq məktubu gözlənilmir.
            EmailConfirmed = true,
            FullName = fullName,
            CreatedAt = DateTime.UtcNow
        };

        var created = await _userManager.CreateAsync(teacher);
        if (!created.Succeeded)
            return ServiceResult<TeacherDto>.Invalid(string.Join(" ", created.Errors.Select(e => e.Description)));

        var role = await _userManager.AddToRoleAsync(teacher, Roles.Teacher);
        if (!role.Succeeded)
        {
            await _userManager.DeleteAsync(teacher);
            return ServiceResult<TeacherDto>.Invalid("Müəllim rolu verilmədi.");
        }

        await SendInviteAsync(teacher, ct);
        await _audit.LogAsync(AuditActions.TeacherCreated, "User", teacher.Id.ToString(), $"{fullName} · {email}", ct);

        return ServiceResult<TeacherDto>.Ok(new TeacherDto
        {
            Id = teacher.Id,
            FullName = teacher.FullName,
            Email = email,
            CreatedAt = teacher.CreatedAt,
            HasPassword = false
        });
    }

    public async Task<ServiceResult<bool>> ResendInviteAsync(Guid teacherId, CancellationToken ct = default)
    {
        var teacher = await _userManager.FindByIdAsync(teacherId.ToString());
        if (teacher is null || !await _userManager.IsInRoleAsync(teacher, Roles.Teacher))
            return ServiceResult<bool>.NotFound("Müəllim tapılmadı.");

        await SendInviteAsync(teacher, ct);
        await _audit.LogAsync(AuditActions.TeacherInvited, "User", teacherId.ToString(), teacher.Email, ct);
        return ServiceResult<bool>.Ok(true);
    }

    public async Task<ServiceResult<bool>> DeleteTeacherAsync(Guid teacherId, CancellationToken ct = default)
    {
        var teacher = await _userManager.FindByIdAsync(teacherId.ToString());
        if (teacher is null || !await _userManager.IsInRoleAsync(teacher, Roles.Teacher))
            return ServiceResult<bool>.NotFound("Müəllim tapılmadı.");

        // Fənləri olan müəllim silinmir: materiallar və tələbələrin göndərdiyi işlər onunla birlikdə getməsin.
        var courseCount = await _db.Courses.CountAsync(c => c.TeacherId == teacherId, ct);
        if (courseCount > 0)
            return ServiceResult<bool>.Invalid($"Müəllimin {courseCount} fənni var — əvvəlcə onlar silinməlidir.");

        var deleted = await _userManager.DeleteAsync(teacher);
        if (!deleted.Succeeded)
            return ServiceResult<bool>.Invalid(string.Join(" ", deleted.Errors.Select(e => e.Description)));

        await _audit.LogAsync(AuditActions.TeacherDeleted, "User", teacherId.ToString(), $"{teacher.FullName} · {teacher.Email}", ct);
        return ServiceResult<bool>.Ok(true);
    }

    /// <summary>
    /// Dəvətdə şifrə və ya birdəfəlik link olmur: müəllim «Şifrəni unutdum» səhifəsindən özü kod istəyir.
    /// Beləcə kodun ömrü qısa qalır və məktub gec oxunanda da axın işləyir.
    /// </summary>
    private Task SendInviteAsync(ApplicationUser teacher, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(teacher.Email))
            return Task.CompletedTask;

        var body = EmailTemplate.Build(
            _webBaseUrl,
            "AZMİU portalında müəllim hesabınız yaradıldı",
            new[]
            {
                $"Salam, <strong>{EmailTemplate.Encode(teacher.FullName)}</strong>!",
                "AZMİU Tələbə Portalında sizin üçün müəllim hesabı açıldı. Hesabın e-poçt ünvanı: " +
                $"<strong>{EmailTemplate.Encode(teacher.Email)}</strong>.",
                "Şifrə təyin etmək üçün «Şifrəni unutdum» səhifəsində bu ünvanı yazın — e-poçtunuza 6 rəqəmli kod gələcək " +
                "və yeni şifrənizi orada quraşdıracaqsınız.",
                "Daxil olduqdan sonra <strong>Bulud</strong> bölməsində qruplarınız üçün fənn aça, dərs materiallarını " +
                "PDF kimi yükləyə və sərbəst iş tapşırıqları verə bilərsiniz."
            },
            buttonText: "Şifrə təyin et",
            buttonUrl: $"{_webBaseUrl}/forgot-password",
            footerNote: "Bu hesabı siz gözləmirdinizsə, tədris şöbəsinə bildirin.");

        return _outbox.EnqueueEmailAsync(
            new EmailMessage(teacher.Email, "AZMİU — müəllim hesabınız hazırdır", body, "TeacherInvite"), ct);
    }
}
