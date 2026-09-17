using Azmiu.Api.Audit;
using Azmiu.Api.Common;
using Azmiu.Api.Data;
using Azmiu.Api.Entities;
using Azmiu.Shared;
using Azmiu.Shared.Dtos;
using Azmiu.Shared.Dtos.Admin;
using Azmiu.Shared.Dtos.Announcements;
using Azmiu.Shared.Enums;
using Microsoft.EntityFrameworkCore;

namespace Azmiu.Api.Announcements;

public interface IAnnouncementService
{
    Task<PagedResult<AnnouncementDto>> ListAsync(AnnouncementListRequest request, Guid? userId, bool isAdmin, CancellationToken ct = default);
    Task<AnnouncementOverviewDto> GetOverviewAsync(Guid? userId, CancellationToken ct = default);
    Task<AnnouncementDto?> GetAsync(int id, Guid? userId, bool isAdmin, CancellationToken ct = default);
    Task<ServiceResult<AnnouncementDto>> CreateAsync(Guid userId, bool isAdmin, CreateAnnouncementRequest request, CancellationToken ct = default);
    Task<ServiceResult<bool>> DeleteAsync(int id, Guid userId, bool isAdmin, CancellationToken ct = default);
    Task<ServiceResult<bool>> TogglePinAsync(int id, CancellationToken ct = default);
}

public class AnnouncementService : IAnnouncementService
{
    public const int StudentDailyLimit = 5;

    private readonly AppDbContext _db;
    private readonly IAuditService _audit;

    public AnnouncementService(AppDbContext db, IAuditService audit)
    {
        _db = db;
        _audit = audit;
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

        if (request.Source is { } source)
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
            University = counts.FirstOrDefault(c => c.Source == AnnouncementSource.University)?.Count ?? 0,
            Student = counts.FirstOrDefault(c => c.Source == AnnouncementSource.Student)?.Count ?? 0,
            Mine = userId is null ? 0 : await _db.Announcements.CountAsync(a => a.AuthorId == userId, ct)
        };
    }

    public Task<AnnouncementDto?> GetAsync(int id, Guid? userId, bool isAdmin, CancellationToken ct = default) =>
        Project(_db.Announcements.AsNoTracking().Where(a => a.Id == id), userId, isAdmin).FirstOrDefaultAsync(ct);

    public async Task<ServiceResult<AnnouncementDto>> CreateAsync(Guid userId, bool isAdmin, CreateAnnouncementRequest request, CancellationToken ct = default)
    {
        var official = isAdmin && request.Official;
        var source = official ? AnnouncementSource.University : AnnouncementSource.Student;
        var allowed = official ? Labels.UniversityCategories : Labels.StudentCategories;

        if (!allowed.Contains(request.Category))
            return ServiceResult<AnnouncementDto>.Invalid("Bu elan növü üçün kateqoriya uyğun deyil.");

        int? facultyId = null;
        if (official && request.FacultyId is { } requestedFaculty)
        {
            if (!await _db.Faculties.AnyAsync(f => f.Id == requestedFaculty, ct))
                return ServiceResult<AnnouncementDto>.Invalid("Fakültə tapılmadı.");
            facultyId = requestedFaculty;
        }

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
            ContactInfo = official || string.IsNullOrWhiteSpace(request.ContactInfo) ? null : request.ContactInfo.Trim(),
            FacultyId = facultyId,
            AuthorId = userId,
            CreatedAt = DateTime.UtcNow
        };

        _db.Announcements.Add(announcement);
        await _db.SaveChangesAsync(ct);

        return ServiceResult<AnnouncementDto>.Ok((await GetAsync(announcement.Id, userId, isAdmin, ct))!);
    }

    public async Task<ServiceResult<bool>> DeleteAsync(int id, Guid userId, bool isAdmin, CancellationToken ct = default)
    {
        var announcement = await _db.Announcements.FirstOrDefaultAsync(a => a.Id == id, ct);
        if (announcement is null)
            return ServiceResult<bool>.NotFound("Elan tapılmadı.");

        if (!isAdmin && announcement.AuthorId != userId)
            return ServiceResult<bool>.Forbidden("Yalnız öz elanınızı silə bilərsiniz.");

        var byAdmin = isAdmin && announcement.AuthorId != userId;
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
            CanDelete = isAdmin || (userId != null && a.AuthorId == userId)
        });
}
