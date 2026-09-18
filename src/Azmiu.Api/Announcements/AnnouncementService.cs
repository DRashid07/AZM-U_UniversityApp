using Azmiu.Api.Audit;
using Azmiu.Api.Common;
using Azmiu.Api.Data;
using Azmiu.Api.Email;
using Azmiu.Api.Entities;
using Azmiu.Api.Notifications;
using Azmiu.Shared;
using Azmiu.Shared.Dtos;
using Azmiu.Shared.Dtos.Admin;
using Azmiu.Shared.Dtos.Announcements;
using Azmiu.Shared.Dtos.Notifications;
using Azmiu.Shared.Enums;
using Microsoft.EntityFrameworkCore;

namespace Azmiu.Api.Announcements;

public interface IAnnouncementService
{
    Task<PagedResult<AnnouncementDto>> ListAsync(AnnouncementListRequest request, Guid? userId, bool isAdmin, CancellationToken ct = default);
    Task<AnnouncementOverviewDto> GetOverviewAsync(Guid? userId, CancellationToken ct = default);
    Task<AnnouncementDto?> GetAsync(int id, Guid? userId, bool isAdmin, CancellationToken ct = default);
    Task<ServiceResult<AnnouncementDto>> CreateAsync(Guid userId, bool isAdmin, bool isTeacher, CreateAnnouncementRequest request, CancellationToken ct = default);

    /// <summary>Müəllif və admin redaktə edir; elanın növü (rəsmi / müəllim / tələbə) dəyişmir.</summary>
    Task<ServiceResult<AnnouncementDto>> UpdateAsync(int id, Guid userId, bool isAdmin, CreateAnnouncementRequest request, CancellationToken ct = default);

    Task<ServiceResult<bool>> DeleteAsync(int id, Guid userId, bool isAdmin, CancellationToken ct = default);
    Task<ServiceResult<bool>> TogglePinAsync(int id, CancellationToken ct = default);
}

public class AnnouncementService : IAnnouncementService
{
    public const int StudentDailyLimit = 5;

    private readonly AppDbContext _db;
    private readonly IAuditService _audit;
    private readonly INotificationService _notifications;

    public AnnouncementService(AppDbContext db, IAuditService audit, INotificationService notifications)
    {
        _db = db;
        _audit = audit;
        _notifications = notifications;
    }

    public async Task<PagedResult<AnnouncementDto>> ListAsync(AnnouncementListRequest request, Guid? userId, bool isAdmin, CancellationToken ct = default)
    {
        var page = Math.Max(1, request.Page);
        var pageSize = Math.Clamp(request.PageSize, 1, 50);

        var query = _db.Announcements.AsNoTracking().AsQueryable();

        if (request.Mine)
        {
            if (userId is null)
                return new PagedResult<AnnouncementDto> { Page = page, PageSize = pageSize };
            query = query.Where(a => a.AuthorId == userId);
        }

        // «Universitet» lenti əməkdaşların hamısını əhatə edir: rəsmi (admin) və müəllim elanları.
        if (request.Source == AnnouncementSource.University)
            query = query.Where(a => a.Source == AnnouncementSource.University || a.Source == AnnouncementSource.Teacher);
        else if (request.Source is { } source)
            query = query.Where(a => a.Source == source);

        if (request.Category is { } category)
            query = query.Where(a => a.Category == category);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim().ToLower();
            query = query.Where(a => a.Title.ToLower().Contains(term) || a.Body.ToLower().Contains(term));
        }

        var total = await query.CountAsync(ct);
        var items = await Project(query
                .OrderByDescending(a => a.IsPinned)
                .ThenByDescending(a => a.CreatedAt)
                .Skip((page - 1) * pageSize)
                .Take(pageSize), userId, isAdmin)
            .ToListAsync(ct);

        return new PagedResult<AnnouncementDto> { Items = items, Page = page, PageSize = pageSize, TotalCount = total };
    }

    public async Task<AnnouncementOverviewDto> GetOverviewAsync(Guid? userId, CancellationToken ct = default)
    {
        var counts = await _db.Announcements
            .GroupBy(a => a.Source)
            .Select(g => new { Source = g.Key, Count = g.Count() })
            .ToListAsync(ct);

        return new AnnouncementOverviewDto
        {
            University = counts.Where(c => c.Source.IsStaff()).Sum(c => c.Count),
            Student = counts.FirstOrDefault(c => c.Source == AnnouncementSource.Student)?.Count ?? 0,
            Mine = userId is null ? 0 : await _db.Announcements.CountAsync(a => a.AuthorId == userId, ct)
        };
    }

    public Task<AnnouncementDto?> GetAsync(int id, Guid? userId, bool isAdmin, CancellationToken ct = default) =>
        Project(_db.Announcements.AsNoTracking().Where(a => a.Id == id), userId, isAdmin).FirstOrDefaultAsync(ct);

    public async Task<ServiceResult<AnnouncementDto>> CreateAsync(Guid userId, bool isAdmin, bool isTeacher, CreateAnnouncementRequest request, CancellationToken ct = default)
    {
        // Təsdiq gözləyən (universitet e-poçtu olmayan) hesab hələ elan yerləşdirə bilmir.
        if (!isAdmin && !isTeacher &&
            await _db.Users.AnyAsync(u => u.Id == userId && u.Approval == AccountApproval.Pending, ct))
            return ServiceResult<AnnouncementDto>.Forbidden("Hesabınız hələ təsdiqlənməyib — elan yerləşdirmək tədris şöbəsinin təsdiqindən sonra açılır.");

        // Admin «rəsmi» seçimi ilə universitet adından yazır; müəllimin elanı həmişə «Müəllim elanı»dır
        // (tələbə elanları arasına düşmür), qalanları tələbə elanıdır.
        var source = isAdmin && request.Official ? AnnouncementSource.University
            : isTeacher ? AnnouncementSource.Teacher
            : AnnouncementSource.Student;

        var check = await ValidateAsync(source, request, ct);
        if (check.Error is not null)
            return ServiceResult<AnnouncementDto>.Invalid(check.Error);

        if (!isAdmin)
        {
            var since = DateTime.UtcNow.AddHours(-24);
            var recent = await _db.Announcements.CountAsync(a => a.AuthorId == userId && a.CreatedAt >= since, ct);
            if (recent >= StudentDailyLimit)
                return ServiceResult<AnnouncementDto>.Invalid($"Son 24 saatda ən çox {StudentDailyLimit} elan yerləşdirə bilərsiniz.");
        }

        var announcement = new Announcement
        {
            Title = request.Title.Trim(),
            Body = request.Body.Trim(),
            Category = request.Category,
            Source = source,
            ContactInfo = source.IsStaff() || string.IsNullOrWhiteSpace(request.ContactInfo) ? null : request.ContactInfo.Trim(),
            FacultyId = check.FacultyId,
            AuthorId = userId,
            CreatedAt = DateTime.UtcNow
        };

        _db.Announcements.Add(announcement);
        await _db.SaveChangesAsync(ct);

        if (source == AnnouncementSource.University)
            await NotifyOfficialAsync(announcement, ct);

        return ServiceResult<AnnouncementDto>.Ok((await GetAsync(announcement.Id, userId, isAdmin, ct))!);
    }

    public async Task<ServiceResult<AnnouncementDto>> UpdateAsync(int id, Guid userId, bool isAdmin, CreateAnnouncementRequest request, CancellationToken ct = default)
    {
        var announcement = await _db.Announcements.FirstOrDefaultAsync(a => a.Id == id, ct);
        if (announcement is null)
            return ServiceResult<AnnouncementDto>.NotFound("Elan tapılmadı.");
        if (!isAdmin && announcement.AuthorId != userId)
            return ServiceResult<AnnouncementDto>.Forbidden("Yalnız öz elanınızı redaktə edə bilərsiniz.");

        var check = await ValidateAsync(announcement.Source, request, ct);
        if (check.Error is not null)
            return ServiceResult<AnnouncementDto>.Invalid(check.Error);

        announcement.Title = request.Title.Trim();
        announcement.Body = request.Body.Trim();
        announcement.Category = request.Category;
        announcement.FacultyId = check.FacultyId;
        announcement.ContactInfo = announcement.Source.IsStaff() || string.IsNullOrWhiteSpace(request.ContactInfo)
            ? null
            : request.ContactInfo.Trim();
        announcement.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);

        // Başqasının elanını dəyişmək idarəetmə əməliyyatıdır — izi qalsın.
        if (announcement.AuthorId != userId)
            await _audit.LogAsync(AuditActions.AnnouncementUpdated, "Announcement", id.ToString(), $"{announcement.Title} (başqasının elanı)", ct);

        return ServiceResult<AnnouncementDto>.Ok((await GetAsync(id, userId, isAdmin, ct))!);
    }

    public async Task<ServiceResult<bool>> DeleteAsync(int id, Guid userId, bool isAdmin, CancellationToken ct = default)
    {
        var announcement = await _db.Announcements.FirstOrDefaultAsync(a => a.Id == id, ct);
        if (announcement is null)
            return ServiceResult<bool>.NotFound("Elan tapılmadı.");

        if (!isAdmin && announcement.AuthorId != userId)
            return ServiceResult<bool>.Forbidden("Yalnız öz elanınızı silə bilərsiniz.");

        var byAdmin = isAdmin && announcement.AuthorId != userId;

        // Elan silinibsə, ona açılmış şikayətlərin mövzusu qalmır — admin siyahısında açıq qalmasınlar.
        await _db.AnnouncementReports
            .Where(r => r.AnnouncementId == id && r.Status == ReportStatus.Open)
            .ExecuteUpdateAsync(s => s
                .SetProperty(r => r.Status, ReportStatus.Resolved)
                .SetProperty(r => r.AdminNote, byAdmin ? "Elan admin tərəfindən silindi." : "Müəllif elanı sildi.")
                .SetProperty(r => r.ResolvedAt, DateTime.UtcNow), ct);

        _db.Announcements.Remove(announcement);
        await _db.SaveChangesAsync(ct);

        await _audit.LogAsync(AuditActions.AnnouncementDeleted, "Announcement", id.ToString(),
            byAdmin ? $"{announcement.Title} (başqasının elanı)" : announcement.Title, ct);
        return ServiceResult<bool>.Ok(true);
    }

    public async Task<ServiceResult<bool>> TogglePinAsync(int id, CancellationToken ct = default)
    {
        var announcement = await _db.Announcements.FirstOrDefaultAsync(a => a.Id == id, ct);
        if (announcement is null)
            return ServiceResult<bool>.NotFound("Elan tapılmadı.");

        announcement.IsPinned = !announcement.IsPinned;
        await _db.SaveChangesAsync(ct);

        await _audit.LogAsync(
            announcement.IsPinned ? AuditActions.AnnouncementPinned : AuditActions.AnnouncementUnpinned,
            "Announcement", id.ToString(), announcement.Title, ct);

        return ServiceResult<bool>.Ok(announcement.IsPinned);
    }

    /// <summary>Kateqoriya elanın növünə uyğun olmalıdır; hədəf fakültə yalnız əməkdaş elanında olur.</summary>
    private async Task<(string? Error, int? FacultyId)> ValidateAsync(AnnouncementSource source, CreateAnnouncementRequest request, CancellationToken ct)
    {
        var staff = source.IsStaff();
        var allowed = staff ? Labels.UniversityCategories : Labels.StudentCategories;
        if (!allowed.Contains(request.Category))
            return ("Bu elan növü üçün kateqoriya uyğun deyil.", null);

        if (!staff || request.FacultyId is not { } facultyId)
            return (null, null);

        return await _db.Faculties.AnyAsync(f => f.Id == facultyId, ct)
            ? (null, facultyId)
            : ("Fakültə tapılmadı.", null);
    }

    /// <summary>
    /// Rəsmi elan tələbələrə (hədəf fakültə varsa, yalnız onun qruplarına) və müəllimlərə bildirişlə çatır.
    /// Təsdiq gözləyən və bloklanmış hesablara getmir.
    /// </summary>
    private async Task NotifyOfficialAsync(Announcement announcement, CancellationToken ct)
    {
        var teacherIds = _db.UserRoles
            .Where(ur => _db.Roles.Any(r => r.Id == ur.RoleId && r.Name == Auth.Roles.Teacher))
            .Select(ur => ur.UserId);

        var recipients = await _db.Users
            .Where(u => u.Id != announcement.AuthorId && u.Approval == AccountApproval.Approved && !u.IsBlocked)
            .Where(u => teacherIds.Contains(u.Id) ||
                        (u.GroupId != null && (announcement.FacultyId == null || u.Group!.FacultyId == announcement.FacultyId)))
            .Select(u => u.Id)
            .ToListAsync(ct);

        var excerpt = announcement.Body.Length > 280 ? announcement.Body[..280].TrimEnd() + "…" : announcement.Body;
        await _notifications.NotifyAsync(recipients, new NotificationMessage(
            NotificationTypes.Announcement,
            announcement.Title,
            $"Yeni rəsmi elan · {Labels.Category(announcement.Category)}",
            $"/announcements/{announcement.Id}",
            "Elanı oxu",
            new[]
            {
                $"Universitetin yeni rəsmi elanı — <strong>{EmailTemplate.Encode(announcement.Title)}</strong>:",
                EmailTemplate.Encode(excerpt).Replace("\n", "<br>")
            }), NotificationEmail.IfEnabled, ct);
    }

    private static IQueryable<AnnouncementDto> Project(IQueryable<Announcement> query, Guid? userId, bool isAdmin) =>
        query.Select(a => new AnnouncementDto
        {
            Id = a.Id,
            Title = a.Title,
            Body = a.Body,
            Source = a.Source,
            Category = a.Category,
            ContactInfo = a.ContactInfo,
            FacultyId = a.FacultyId,
            FacultyName = a.Faculty != null ? a.Faculty.Name : null,
            IsPinned = a.IsPinned,
            AuthorId = a.AuthorId,
            AuthorName = a.Author!.FullName,
            AuthorGroup = a.Author.Group != null ? a.Author.Group.Code : null,
            CreatedAt = a.CreatedAt,
            UpdatedAt = a.UpdatedAt,
            CanDelete = isAdmin || (userId != null && a.AuthorId == userId)
        });
}
