using Azmiu.Api.Audit;
using Azmiu.Api.Cloud;
using Azmiu.Api.Common;
using Azmiu.Api.Data;
using Azmiu.Api.Email;
using Azmiu.Api.Entities;
using Azmiu.Api.Notifications;
using Azmiu.Api.Seo;
using Azmiu.Api.Storage;
using Azmiu.Shared;
using Azmiu.Shared.Academic;
using Azmiu.Shared.Dtos;
using Azmiu.Shared.Dtos.Admin;
using Azmiu.Shared.Dtos.Announcements;
using Azmiu.Shared.Dtos.Notifications;
using Azmiu.Shared.Enums;
using Azmiu.Shared.Seo;
using Microsoft.EntityFrameworkCore;

namespace Azmiu.Api.Announcements;

public interface IAnnouncementService
{
    Task<PagedResult<AnnouncementDto>> ListAsync(AnnouncementListRequest request, Guid? userId, bool isAdmin, CancellationToken ct = default);
    Task<AnnouncementOverviewDto> GetOverviewAsync(Guid? userId, CancellationToken ct = default);
    Task<AnnouncementDto?> GetAsync(int id, Guid? userId, bool isAdmin, CancellationToken ct = default);

    /// <summary>Kanonik (slug-lı) ünvanla açılış.</summary>
    Task<AnnouncementDto?> GetBySlugAsync(string slug, Guid? userId, bool isAdmin, CancellationToken ct = default);
    Task<ServiceResult<AnnouncementDto>> CreateAsync(Guid userId, bool isAdmin, bool isTeacher, CreateAnnouncementRequest request, CancellationToken ct = default);

    /// <summary>Müəllif və admin redaktə edir; elanın növü (rəsmi / müəllim / tələbə) dəyişmir.</summary>
    Task<ServiceResult<AnnouncementDto>> UpdateAsync(int id, Guid userId, bool isAdmin, CreateAnnouncementRequest request, CancellationToken ct = default);

    Task<ServiceResult<bool>> DeleteAsync(int id, Guid userId, bool isAdmin, CancellationToken ct = default);
    Task<ServiceResult<bool>> TogglePinAsync(int id, CancellationToken ct = default);

    /// <summary>Elanın şəkli (bir dənə): köhnəsi varsa əvəz olunur. Metaməlumat (GPS və s.) silinir.</summary>
    Task<ServiceResult<AnnouncementDto>> SetImageAsync(int id, Guid userId, bool isAdmin, UploadPayload file, CancellationToken ct = default);

    Task<ServiceResult<AnnouncementDto>> RemoveImageAsync(int id, Guid userId, bool isAdmin, CancellationToken ct = default);

    /// <summary>Şəklin özü: müddəti bitmiş elanın şəklini yalnız müəllif və admin açır.</summary>
    Task<ServiceResult<AnnouncementImage>> OpenImageAsync(int id, Guid? userId, bool isAdmin, CancellationToken ct = default);

    /// <summary>Müddəti <see cref="AnnouncementRules.PurgeAfterDays"/> gündən çox əvvəl bitmiş tələbə elanlarını silir.</summary>
    Task<int> PurgeExpiredAsync(CancellationToken ct = default);
}

public sealed record AnnouncementImage(Stream Content, string ContentType, bool IsPublic);

public class AnnouncementService : IAnnouncementService
{
    public const int StudentDailyLimit = 5;

    private readonly AppDbContext _db;
    private readonly IAuditService _audit;
    private readonly INotificationService _notifications;
    private readonly IFileStorage _storage;
    private readonly ILogger<AnnouncementService> _logger;

    public AnnouncementService(AppDbContext db, IAuditService audit, INotificationService notifications, IFileStorage storage, ILogger<AnnouncementService> logger)
    {
        _db = db;
        _audit = audit;
        _notifications = notifications;
        _storage = storage;
        _logger = logger;
    }

    public async Task<PagedResult<AnnouncementDto>> ListAsync(AnnouncementListRequest request, Guid? userId, bool isAdmin, CancellationToken ct = default)
    {
        var page = Math.Max(1, request.Page);
        var pageSize = Math.Clamp(request.PageSize, 1, 50);

        var query = _db.Announcements.AsNoTracking().AsQueryable();
        var now = DateTime.UtcNow;

        if (request.Mine)
        {
            if (userId is null)
                return new PagedResult<AnnouncementDto> { Page = page, PageSize = pageSize };
            query = query.Where(a => a.AuthorId == userId);
        }
        else if (!(isAdmin && request.IncludeExpired))
        {
            // Müddəti bitmiş elan lentlərdə görünmür; müəllif onu «Mənim elanlarım»da görüb uzada bilər.
            query = query.Where(a => a.ExpiresAt == null || a.ExpiresAt > now);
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
                .Take(pageSize), userId, isAdmin, now)
            .ToListAsync(ct);

        return new PagedResult<AnnouncementDto> { Items = items, Page = page, PageSize = pageSize, TotalCount = total };
    }

    public async Task<AnnouncementOverviewDto> GetOverviewAsync(Guid? userId, CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        var counts = await _db.Announcements
            .Where(a => a.ExpiresAt == null || a.ExpiresAt > now)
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

    /// <summary>
    /// Müddəti bitmiş elan yalnız müəllifə və adminə qaytarılır — başqaları üçün o, silinmiş kimidir
    /// (məs. «itirilmiş əşya» elanındakı telefon nömrəsi linklə açılmağa davam etməsin).
    /// </summary>
    public async Task<AnnouncementDto?> GetAsync(int id, Guid? userId, bool isAdmin, CancellationToken ct = default)
    {
        var item = await Project(_db.Announcements.AsNoTracking().Where(a => a.Id == id), userId, isAdmin, DateTime.UtcNow).FirstOrDefaultAsync(ct);
        return item is { IsExpired: true, CanDelete: false } ? null : item;
    }

    /// <summary>Kanonik ünvanla açılış: /announcements/payiz-semestrinin-cedveli.</summary>
    public async Task<AnnouncementDto?> GetBySlugAsync(string slug, Guid? userId, bool isAdmin, CancellationToken ct = default)
    {
        if (!Slugger.IsWellFormed(slug))
            return null;

        var item = await Project(_db.Announcements.AsNoTracking().Where(a => a.Slug == slug), userId, isAdmin, DateTime.UtcNow).FirstOrDefaultAsync(ct);
        return item is { IsExpired: true, CanDelete: false } ? null : item;
    }

    /// <summary>Unikal slug: eyni başlıqlı elan varsa sonuna rəqəm düşür.</summary>
    private Task<string> AllocateSlugAsync(string title, CancellationToken ct) =>
        SlugAllocator.AllocateAsync(title, "elan", (candidate, token) => _db.Announcements.AnyAsync(a => a.Slug == candidate, token), ct);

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

        var expiry = Expiry(source, request.ExpiresOn);
        if (expiry.Error is not null)
            return ServiceResult<AnnouncementDto>.Invalid(expiry.Error);

        if (!isAdmin)
        {
            var since = DateTime.UtcNow.AddHours(-24);
            var recent = await _db.Announcements.CountAsync(a => a.AuthorId == userId && a.CreatedAt >= since, ct);
            if (recent >= StudentDailyLimit)
                return ServiceResult<AnnouncementDto>.Invalid($"Son 24 saatda ən çox {StudentDailyLimit} elan yerləşdirə bilərsiniz.");
        }

        var announcement = new Announcement
        {
            Slug = await AllocateSlugAsync(request.Title, ct),
            Title = request.Title.Trim(),
            Body = request.Body.Trim(),
            Category = request.Category,
            Source = source,
            ContactInfo = source.IsStaff() || string.IsNullOrWhiteSpace(request.ContactInfo) ? null : request.ContactInfo.Trim(),
            FacultyId = check.FacultyId,
            AuthorId = userId,
            ExpiresAt = expiry.ExpiresAt,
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

        var expiry = Expiry(announcement.Source, request.ExpiresOn);
        if (expiry.Error is not null)
            return ServiceResult<AnnouncementDto>.Invalid(expiry.Error);

        // Slug başlıq dəyişəndə sabit qalır — köhnə linklər qırılmasın; yalnız hələ slugsuz (köhnə) elana verilir.
        announcement.Slug ??= await AllocateSlugAsync(request.Title, ct);
        announcement.ExpiresAt = expiry.ExpiresAt;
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
        if (announcement.ImagePath is not null)
            await DeleteImagesAsync(_storage, _logger, id, ct);

        await _audit.LogAsync(AuditActions.AnnouncementDeleted, "Announcement", id.ToString(),
            byAdmin ? $"{announcement.Title} (başqasının elanı)" : announcement.Title, ct);
        return ServiceResult<bool>.Ok(true);
    }

    public async Task<ServiceResult<AnnouncementDto>> SetImageAsync(int id, Guid userId, bool isAdmin, UploadPayload file, CancellationToken ct = default)
    {
        var announcement = await _db.Announcements.FirstOrDefaultAsync(a => a.Id == id, ct);
        if (announcement is null)
            return ServiceResult<AnnouncementDto>.NotFound("Elan tapılmadı.");
        if (!isAdmin && announcement.AuthorId != userId)
            return ServiceResult<AnnouncementDto>.Forbidden("Yalnız öz elanınızın şəklini dəyişə bilərsiniz.");

        if (file.Length > AnnouncementRules.ImageMaxBytes)
            return ServiceResult<AnnouncementDto>.Invalid($"Şəkil ən çox {Azmiu.Shared.Dtos.Cloud.CloudLimits.Size(AnnouncementRules.ImageMaxBytes)} ola bilər.");

        using var buffer = new MemoryStream();
        await file.Content.CopyToAsync(buffer, ct);
        var bytes = buffer.ToArray();

        var check = UploadRules.Validate(file.FileName, bytes.Length, bytes.AsSpan(0, Math.Min(bytes.Length, UploadRules.SignatureLength)),
            AnnouncementRules.ImageExtensions, AnnouncementRules.ImageMaxBytes);
        if (!check.Succeeded)
            return ServiceResult<AnnouncementDto>.Invalid(check.Error!);

        if (ImageMetadata.Strip(bytes, check.Extension) is not { } clean)
            return ServiceResult<AnnouncementDto>.Invalid("Şəkil faylı zədələnib və ya oxunmadı — başqa şəkil seçin.");
        var extension = check.Extension == ".jpeg" ? ".jpg" : check.Extension;
        var path = StoragePaths.AnnouncementImage(id, extension);
        await _storage.SaveAsync(path, new MemoryStream(clean), check.ContentType, ct);

        var previous = announcement.ImagePath;
        announcement.ImagePath = path;
        announcement.ImageContentType = check.ContentType;
        await _db.SaveChangesAsync(ct);

        if (previous is not null)
            await SafeDeleteAsync(previous, ct);

        return ServiceResult<AnnouncementDto>.Ok((await GetAsync(id, userId, isAdmin, ct))!);
    }

    public async Task<ServiceResult<AnnouncementDto>> RemoveImageAsync(int id, Guid userId, bool isAdmin, CancellationToken ct = default)
    {
        var announcement = await _db.Announcements.FirstOrDefaultAsync(a => a.Id == id, ct);
        if (announcement is null)
            return ServiceResult<AnnouncementDto>.NotFound("Elan tapılmadı.");
        if (!isAdmin && announcement.AuthorId != userId)
            return ServiceResult<AnnouncementDto>.Forbidden("Yalnız öz elanınızın şəklini silə bilərsiniz.");

        if (announcement.ImagePath is { } path)
        {
            announcement.ImagePath = null;
            announcement.ImageContentType = null;
            await _db.SaveChangesAsync(ct);
            await SafeDeleteAsync(path, ct);
        }

        return ServiceResult<AnnouncementDto>.Ok((await GetAsync(id, userId, isAdmin, ct))!);
    }

    public async Task<ServiceResult<AnnouncementImage>> OpenImageAsync(int id, Guid? userId, bool isAdmin, CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        var image = await _db.Announcements.AsNoTracking()
            .Where(a => a.Id == id && a.ImagePath != null)
            .Select(a => new { a.ImagePath, a.ImageContentType, a.AuthorId, Expired = a.ExpiresAt != null && a.ExpiresAt <= now })
            .FirstOrDefaultAsync(ct);

        if (image is null || (image.Expired && !isAdmin && image.AuthorId != userId))
            return ServiceResult<AnnouncementImage>.NotFound("Şəkil tapılmadı.");

        try
        {
            var stream = await _storage.OpenReadAsync(image.ImagePath!, ct);
            return ServiceResult<AnnouncementImage>.Ok(new AnnouncementImage(stream, image.ImageContentType ?? "application/octet-stream", !image.Expired));
        }
        catch (FileNotFoundException)
        {
            _logger.LogWarning("Elan şəkli anbarda yoxdur: {Path}", image.ImagePath);
            return ServiceResult<AnnouncementImage>.NotFound("Şəkil tapılmadı.");
        }
    }

    /// <summary>Bir partiyada silinən elan sayı; partiyalar növbə ilə, köhnədən təzəyə, hamısı bitənə qədər gedir.</summary>
    private const int PurgeBatchSize = 200;

    public async Task<int> PurgeExpiredAsync(CancellationToken ct = default)
    {
        var total = 0;
        int removed;
        do
        {
            removed = await PurgeBatchAsync(ct);
            total += removed;
        } while (removed == PurgeBatchSize);

        return total;
    }

    private async Task<int> PurgeBatchAsync(CancellationToken ct)
    {
        var before = DateTime.UtcNow.AddDays(-AnnouncementRules.PurgeAfterDays);
        var expired = await _db.Announcements
            .Where(a => a.Source == AnnouncementSource.Student && a.ExpiresAt != null && a.ExpiresAt < before)
            .OrderBy(a => a.ExpiresAt)
            .Select(a => new { a.Id, a.ImagePath })
            .Take(PurgeBatchSize)
            .ToListAsync(ct);
        if (expired.Count == 0)
            return 0;

        var ids = expired.Select(a => a.Id).ToList();
        await _db.AnnouncementReports
            .Where(r => r.AnnouncementId != null && ids.Contains(r.AnnouncementId.Value) && r.Status == ReportStatus.Open)
            .ExecuteUpdateAsync(s => s
                .SetProperty(r => r.Status, ReportStatus.Resolved)
                .SetProperty(r => r.AdminNote, "Elanın müddəti bitdiyi üçün silindi.")
                .SetProperty(r => r.ResolvedAt, DateTime.UtcNow), ct);
        await _db.Announcements.Where(a => ids.Contains(a.Id)).ExecuteDeleteAsync(ct);

        foreach (var item in expired.Where(a => a.ImagePath is not null))
            await DeleteImagesAsync(_storage, _logger, item.Id, ct);

        return expired.Count;
    }

    /// <summary>Elanın şəkil qovluğu — elan hansı yolla silinirsə silinsin (müəllif, admin, şikayət, hesabın silinməsi).</summary>
    public static async Task DeleteImagesAsync(IFileStorage storage, ILogger logger, int announcementId, CancellationToken ct)
    {
        try
        {
            await storage.DeletePrefixAsync(StoragePaths.AnnouncementFolder(announcementId), ct);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Elanın şəkli silinmədi: {AnnouncementId}", announcementId);
        }
    }

    private async Task SafeDeleteAsync(string path, CancellationToken ct)
    {
        try
        {
            await _storage.DeleteAsync(path, ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Köhnə elan şəkli silinmədi: {Path}", path);
        }
    }

    /// <summary>
    /// Son gün → saxlanılan an. Tələbə elanı həmişə müddətlidir (boşdursa 30 gün); rəsmi və müəllim elanı
    /// boş qalanda müddətsizdir.
    /// </summary>
    private static (DateTime? ExpiresAt, string? Error) Expiry(AnnouncementSource source, DateOnly? lastDay)
    {
        var today = AzClock.Today;
        var staff = source.IsStaff();

        if (lastDay is not { } day)
            return staff ? (null, null) : (AnnouncementRules.ExpiresAtFor(today.AddDays(AnnouncementRules.StudentDefaultDays)), null);

        if (day < today)
            return (null, "Elanın son günü bu gündən əvvəl ola bilməz.");

        var max = staff ? AnnouncementRules.StaffMaxDays : AnnouncementRules.StudentMaxDays;
        if (day > today.AddDays(max))
            return (null, staff
                ? $"Müddət ən çox {max} gün ola bilər — daha uzun elan üçün son günü boş qoyun."
                : $"Tələbə elanı ən çox {max} gün göstərilir. Müddət bitəndə elanı yenidən uzada bilərsiniz.");

        return (AnnouncementRules.ExpiresAtFor(day), null);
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

    private static IQueryable<AnnouncementDto> Project(IQueryable<Announcement> query, Guid? userId, bool isAdmin, DateTime now) =>
        query.Select(a => new AnnouncementDto
        {
            ExpiresAt = a.ExpiresAt,
            IsExpired = a.ExpiresAt != null && a.ExpiresAt <= now,
            // Yekun proyeksiyada .NET-də hesablanır: faylın təsadüfi adı həm də şəklin versiyasıdır.
            ImageVersion = ImageVersionOf(a.ImagePath),
            Id = a.Id,
            Slug = a.Slug,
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

    private static string? ImageVersionOf(string? path) =>
        path is null ? null : Path.GetFileNameWithoutExtension(path) is { Length: >= 12 } name ? name[..12] : "1";
}
