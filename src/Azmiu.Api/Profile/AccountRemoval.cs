using Azmiu.Api.Common;
using Azmiu.Api.Data;
using Azmiu.Api.Entities;
using Azmiu.Api.Storage;
using Azmiu.Shared.Enums;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Azmiu.Api.Profile;

public interface IAccountRemoval
{
    /// <summary>
    /// Hesabı və ona bağlı hər şeyi silir: elanlar, sərbəst işlər (fayllarla birlikdə), bildirişlər, sorğular,
    /// sessiyalar. Müəllimin fənləri varsa silinmir — fənlərdə tələbələrin işləri var, onlar birdən itməməlidir.
    /// </summary>
    Task<ServiceResult<bool>> RemoveAsync(ApplicationUser user, CancellationToken ct = default);
}

public class AccountRemoval : IAccountRemoval
{
    private readonly AppDbContext _db;
    private readonly UserManager<ApplicationUser> _users;
    private readonly IFileStorage _storage;
    private readonly ILogger<AccountRemoval> _logger;

    public AccountRemoval(AppDbContext db, UserManager<ApplicationUser> users, IFileStorage storage, ILogger<AccountRemoval> logger)
    {
        _db = db;
        _users = users;
        _storage = storage;
        _logger = logger;
    }

    public async Task<ServiceResult<bool>> RemoveAsync(ApplicationUser user, CancellationToken ct = default)
    {
        var courses = await _db.Courses.CountAsync(c => c.TeacherId == user.Id, ct);
        if (courses > 0)
            return ServiceResult<bool>.Invalid($"Buludda {courses} fənniniz var — əvvəlcə onları silin (tələbələrin işləri də onlarla gedir).");

        // Fayllar bazadan sonra silinir: yollar əvvəlcədən götürülür, çünki sətirlər cascade ilə gedəcək.
        var files = await _db.Submissions
            .Where(s => s.StudentId == user.Id)
            .Select(s => s.StoragePath)
            .ToListAsync(ct);
        var announcementsWithImages = await _db.Announcements
            .Where(a => a.AuthorId == user.Id && a.ImagePath != null)
            .Select(a => a.Id)
            .ToListAsync(ct);

        // Elanları istifadəçi ilə birlikdə gedir — onlara açılmış şikayətlər açıq qalıb adminin siyahısını tutmasın.
        await _db.AnnouncementReports
            .Where(r => r.Status == ReportStatus.Open && r.Announcement!.AuthorId == user.Id)
            .ExecuteUpdateAsync(s => s
                .SetProperty(r => r.Status, ReportStatus.Resolved)
                .SetProperty(r => r.AdminNote, "Elanın müəllifi hesabını silib — elan da silindi.")
                .SetProperty(r => r.ResolvedAt, DateTime.UtcNow), ct);

        var deleted = await _users.DeleteAsync(user);
        if (!deleted.Succeeded)
        {
            _logger.LogError("Hesab silinmədi {UserId}: {Errors}", user.Id, string.Join("; ", deleted.Errors.Select(e => e.Code)));
            return ServiceResult<bool>.Invalid("Hesab silinmədi. Bir az sonra yenidən cəhd edin.");
        }

        foreach (var path in files)
        {
            try
            {
                await _storage.DeleteAsync(path, ct);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Silinən hesabın faylı qaldı: {Path}", path);
            }
        }

        foreach (var announcementId in announcementsWithImages)
            await Announcements.AnnouncementService.DeleteImagesAsync(_storage, _logger, announcementId, ct);

        return ServiceResult<bool>.Ok(true);
    }
}
