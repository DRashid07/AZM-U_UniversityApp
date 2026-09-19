using Azmiu.Api.Audit;
using Azmiu.Api.Common;
using Azmiu.Api.Data;
using Azmiu.Api.Entities;
using Azmiu.Api.Notifications;
using Azmiu.Shared;
using Azmiu.Shared.Dtos.Admin;
using Azmiu.Shared.Dtos.Announcements;
using Azmiu.Shared.Dtos.Notifications;
using Azmiu.Shared.Enums;
using Microsoft.EntityFrameworkCore;

namespace Azmiu.Api.Reports;

public interface IReportService
{
    Task<ServiceResult<bool>> CreateAsync(Guid reporterId, int announcementId, CreateReportRequest request, CancellationToken ct = default);
    Task<List<ReportDto>> ListAsync(ReportStatus? status, CancellationToken ct = default);

    /// <summary>Qərar elanın bütün açıq şikayətlərinə aiddir: admin elana bir dəfə baxır.</summary>
    Task<ServiceResult<bool>> ResolveAsync(Guid adminId, int reportId, ResolveReportRequest request, CancellationToken ct = default);

    Task<ServiceResult<bool>> DismissAsync(Guid adminId, int reportId, string? note, CancellationToken ct = default);
}

public class ReportService : IReportService
{
    private readonly AppDbContext _db;
    private readonly INotificationService _notifications;
    private readonly IAuditService _audit;
    private readonly Storage.IFileStorage _storage;
    private readonly ILogger<ReportService> _logger;

    public ReportService(AppDbContext db, INotificationService notifications, IAuditService audit,
        Storage.IFileStorage storage, ILogger<ReportService> logger)
    {
        _storage = storage;
        _logger = logger;
        _db = db;
        _notifications = notifications;
        _audit = audit;
    }

    public async Task<ServiceResult<bool>> CreateAsync(Guid reporterId, int announcementId, CreateReportRequest request, CancellationToken ct = default)
    {
        if (!Enum.IsDefined(request.Reason))
            return ServiceResult<bool>.Invalid("Şikayətin səbəbini seçin.");

        var announcement = await _db.Announcements.AsNoTracking()
            .Where(a => a.Id == announcementId)
            .Select(a => new { a.Id, a.Title, a.AuthorId })
            .FirstOrDefaultAsync(ct);
        if (announcement is null)
            return ServiceResult<bool>.NotFound("Elan tapılmadı.");
        if (announcement.AuthorId == reporterId)
            return ServiceResult<bool>.Invalid("Öz elanınızı şikayət edə bilməzsiniz — onu redaktə edin və ya silin.");

        var reporter = await _db.Users.AsNoTracking()
            .Where(u => u.Id == reporterId)
            .Select(u => new { u.FullName, u.Approval })
            .FirstOrDefaultAsync(ct);
        if (reporter is null)
            return ServiceResult<bool>.NotFound("Hesab tapılmadı.");
        if (reporter.Approval == AccountApproval.Pending)
            return ServiceResult<bool>.Forbidden("Hesabınız hələ təsdiqlənməyib — şikayət təsdiqdən sonra açılır.");

        if (await _db.AnnouncementReports.AnyAsync(r => r.ReporterId == reporterId && r.AnnouncementId == announcementId, ct))
            return ServiceResult<bool>.Invalid("Bu elanı artıq şikayət etmisiniz — admin baxacaq.");

        _db.AnnouncementReports.Add(new AnnouncementReport
        {
            AnnouncementId = announcement.Id,
            AnnouncementTitle = announcement.Title,
            ReporterId = reporterId,
            Reason = request.Reason,
            Comment = string.IsNullOrWhiteSpace(request.Comment) ? null : request.Comment.Trim(),
            Status = ReportStatus.Open
        });

        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            // Unikal indeks: eyni anda iki dəfə göndərilib.
            return ServiceResult<bool>.Invalid("Bu elanı artıq şikayət etmisiniz — admin baxacaq.");
        }

        await _notifications.NotifyAdminsAsync(new NotificationMessage(
            NotificationTypes.Report,
            "Yeni şikayət",
            $"«{announcement.Title}» — {Labels.Report(request.Reason).ToLowerInvariant()}",
            "/admin?tab=reports"), ct);

        return ServiceResult<bool>.Ok(true);
    }

    public async Task<List<ReportDto>> ListAsync(ReportStatus? status, CancellationToken ct = default)
    {
        var query = _db.AnnouncementReports.AsNoTracking();
        if (status is { } value)
            query = query.Where(r => r.Status == value);

        var reports = await query
            .OrderByDescending(r => r.CreatedAt)
            .Take(200)
            .Select(r => new ReportDto
            {
                Id = r.Id,
                AnnouncementId = r.AnnouncementId,
                AnnouncementTitle = r.AnnouncementTitle,
                AnnouncementAuthor = r.Announcement != null ? r.Announcement.Author!.FullName : null,
                ReporterName = r.Reporter!.FullName,
                Reason = r.Reason,
                Comment = r.Comment,
                Status = r.Status,
                AdminNote = r.AdminNote,
                CreatedAt = r.CreatedAt,
                ResolvedAt = r.ResolvedAt
            })
            .ToListAsync(ct);

        var announcementIds = reports.Where(r => r.AnnouncementId != null).Select(r => r.AnnouncementId!.Value).Distinct().ToList();
        var openCounts = await _db.AnnouncementReports
            .Where(r => r.Status == ReportStatus.Open && r.AnnouncementId != null && announcementIds.Contains(r.AnnouncementId.Value))
            .GroupBy(r => r.AnnouncementId!.Value)
            .Select(g => new { Id = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Id, x => x.Count, ct);

        foreach (var report in reports)
            report.OpenReportsForAnnouncement = report.AnnouncementId is { } id ? openCounts.GetValueOrDefault(id) : 0;

        return reports;
    }

    public async Task<ServiceResult<bool>> ResolveAsync(Guid adminId, int reportId, ResolveReportRequest request, CancellationToken ct = default)
    {
        var report = await _db.AnnouncementReports.AsNoTracking().FirstOrDefaultAsync(r => r.Id == reportId, ct);
        if (report is null)
            return ServiceResult<bool>.NotFound("Şikayət tapılmadı.");
        if (report.Status != ReportStatus.Open)
            return ServiceResult<bool>.Invalid("Bu şikayətə artıq baxılıb.");

        var note = Clean(request.Note) ?? (request.DeleteAnnouncement ? "Elan qaydaları pozduğu üçün silindi." : null);
        var reporters = await CloseAsync(adminId, report, ReportStatus.Resolved, note, ct);

        if (request.DeleteAnnouncement && report.AnnouncementId is { } announcementId)
        {
            // Şikayətlər elanla silinmir (FK boşalır) — qərarın izi və şikayətçilərə cavab qalır.
            var announcement = await _db.Announcements.FirstOrDefaultAsync(a => a.Id == announcementId, ct);
            if (announcement is not null)
            {
                _db.Announcements.Remove(announcement);
                await _db.SaveChangesAsync(ct);
                if (announcement.ImagePath is not null)
                    await Announcements.AnnouncementService.DeleteImagesAsync(_storage, _logger, announcementId, ct);
                await _audit.LogAsync(AuditActions.AnnouncementDeleted, "Announcement", announcementId.ToString(),
                    $"{announcement.Title} (şikayət əsasında)", ct);
            }
        }

        await _audit.LogAsync(AuditActions.ReportResolved, "Announcement", report.AnnouncementId?.ToString(),
            $"{report.AnnouncementTitle}" + (request.DeleteAnnouncement ? " · elan silindi" : string.Empty), ct);

        await _notifications.NotifyAsync(reporters, new NotificationMessage(
            NotificationTypes.Report,
            "Şikayətiniz qəbul edildi",
            $"«{report.AnnouncementTitle}» barədə şikayətinizə baxıldı." + (note is null ? string.Empty : $" {note}")),
            NotificationEmail.None, ct);

        return ServiceResult<bool>.Ok(true);
    }

    public async Task<ServiceResult<bool>> DismissAsync(Guid adminId, int reportId, string? note, CancellationToken ct = default)
    {
        var report = await _db.AnnouncementReports.AsNoTracking().FirstOrDefaultAsync(r => r.Id == reportId, ct);
        if (report is null)
            return ServiceResult<bool>.NotFound("Şikayət tapılmadı.");
        if (report.Status != ReportStatus.Open)
            return ServiceResult<bool>.Invalid("Bu şikayətə artıq baxılıb.");

        var clean = Clean(note);
        var reporters = await CloseAsync(adminId, report, ReportStatus.Dismissed, clean, ct);

        await _audit.LogAsync(AuditActions.ReportDismissed, "Announcement", report.AnnouncementId?.ToString(), report.AnnouncementTitle, ct);
        await _notifications.NotifyAsync(reporters, new NotificationMessage(
            NotificationTypes.Report,
            "Şikayətinizə baxıldı",
            $"«{report.AnnouncementTitle}» elanında qayda pozuntusu tapılmadı." + (clean is null ? string.Empty : $" {clean}"),
            report.AnnouncementId is { } id ? $"/announcements/{id}" : null), NotificationEmail.None, ct);

        return ServiceResult<bool>.Ok(true);
    }

    /// <summary>Eyni elanın bütün açıq şikayətlərini bağlayır, şikayətçiləri qaytarır.</summary>
    private async Task<List<Guid>> CloseAsync(Guid adminId, AnnouncementReport report, ReportStatus status, string? note, CancellationToken ct)
    {
        var open = _db.AnnouncementReports.Where(r => r.Status == ReportStatus.Open &&
            (report.AnnouncementId != null ? r.AnnouncementId == report.AnnouncementId : r.Id == report.Id));

        var reporters = await open.Select(r => r.ReporterId).Distinct().ToListAsync(ct);
        await open.ExecuteUpdateAsync(s => s
            .SetProperty(r => r.Status, status)
            .SetProperty(r => r.AdminNote, note)
            .SetProperty(r => r.ResolvedById, adminId)
            .SetProperty(r => r.ResolvedAt, DateTime.UtcNow), ct);

        return reporters;
    }

    private static string? Clean(string? note) => string.IsNullOrWhiteSpace(note) ? null : note.Trim();
}
