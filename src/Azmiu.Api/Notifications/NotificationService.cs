using Azmiu.Api.Auth;
using Azmiu.Api.Data;
using Azmiu.Api.Email;
using Azmiu.Api.Entities;
using Azmiu.Api.Hosting;
using Azmiu.Api.Outbox;
using Azmiu.Shared.Dtos.Notifications;
using Azmiu.Shared.Enums;
using Microsoft.EntityFrameworkCore;

namespace Azmiu.Api.Notifications;

/// <summary>Bildirişin məktubu nə vaxt gedir.</summary>
public enum NotificationEmail
{
    /// <summary>Yalnız saytda (zəngdə).</summary>
    None,

    /// <summary>İstifadəçi profildə bildiriş məktublarını söndürməyibsə (tapşırıq, qiymət, elan).</summary>
    IfEnabled,

    /// <summary>Hesab hadisəsi (təsdiq, qrup dəyişikliyi) — seçimdən asılı olmayaraq.</summary>
    Always
}

/// <param name="Type"><see cref="NotificationTypes"/>.</param>
/// <param name="Link">Portal daxilində yol; məktubda düymə olur.</param>
/// <param name="EmailParagraphs">Məktubun mətni (HTML, istifadəçi mətni <see cref="EmailTemplate.Encode"/> ilə). Boşdursa <paramref name="Message"/> götürülür.</param>
public sealed record NotificationMessage(
    string Type,
    string Title,
    string Message,
    string? Link = null,
    string? ButtonText = null,
    IReadOnlyList<string>? EmailParagraphs = null);

public interface INotificationService
{
    /// <summary>
    /// Bildiriş yazır və (lazımdırsa) məktubu növbəyə qoyur. Xəta əsas əməliyyatı pozmur — audit kimi, sadəcə loqlanır:
    /// tapşırıq yaradılıbsa, məktubun getməməsi onu geri qaytarmamalıdır.
    /// </summary>
    Task NotifyAsync(IReadOnlyCollection<Guid> userIds, NotificationMessage message, NotificationEmail email, CancellationToken ct = default);

    /// <summary>Adminlərə — yalnız saytda (şikayət, qrup sorğusu).</summary>
    Task NotifyAdminsAsync(NotificationMessage message, CancellationToken ct = default);

    /// <summary>Qrupun təsdiqlənmiş, bloklanmamış tələbələri — buluddakı yeniliklərin alıcıları.</summary>
    Task<List<Guid>> GroupStudentsAsync(int groupId, CancellationToken ct = default);

    Task<NotificationListDto> ListAsync(Guid userId, int limit, int offset, CancellationToken ct = default);
    Task<int> CountUnreadAsync(Guid userId, CancellationToken ct = default);
    Task<int> MarkReadAsync(Guid userId, int notificationId, CancellationToken ct = default);
    Task MarkAllReadAsync(Guid userId, CancellationToken ct = default);
}

public class NotificationService : INotificationService
{
    public const int DefaultLimit = 20;
    public const int MaxLimit = 100;

    private readonly AppDbContext _db;
    private readonly IOutboxWriter _outbox;
    private readonly PortalUrls _urls;
    private readonly ILogger<NotificationService> _logger;

    public NotificationService(AppDbContext db, IOutboxWriter outbox, PortalUrls urls, ILogger<NotificationService> logger)
    {
        _db = db;
        _outbox = outbox;
        _urls = urls;
        _logger = logger;
    }

    public async Task NotifyAsync(IReadOnlyCollection<Guid> userIds, NotificationMessage message, NotificationEmail email, CancellationToken ct = default)
    {
        var recipients = userIds.Distinct().ToList();
        if (recipients.Count == 0)
            return;

        var rows = recipients.Select(userId => new Notification
        {
            UserId = userId,
            Type = Truncate(message.Type, 30),
            Title = Truncate(message.Title, 200),
            Message = Truncate(message.Message, 1000),
            Link = message.Link is null ? null : Truncate(message.Link, 300)
        }).ToList();

        try
        {
            _db.Notifications.AddRange(rows);
            await _db.SaveChangesAsync(ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            foreach (var row in rows)
                _db.Entry(row).State = EntityState.Detached;
            _logger.LogError(ex, "Bildiriş yazılmadı: {Type} «{Title}» ({Count} alıcı)", message.Type, message.Title, recipients.Count);
            return;
        }

        if (email == NotificationEmail.None)
            return;

        try
        {
            var addresses = await _db.Users
                .AsNoTracking()
                .Where(u => recipients.Contains(u.Id) && u.EmailConfirmed && !u.IsBlocked && u.Email != null)
                .Where(u => email == NotificationEmail.Always || u.EmailNotifications)
                .Select(u => new { u.Email, u.FullName })
                .ToListAsync(ct);

            var paragraphs = message.EmailParagraphs ?? new[] { EmailTemplate.Encode(message.Message) };
            var emails = addresses.Select(a => new EmailMessage(
                a.Email!,
                $"AZMİU — {message.Title}",
                EmailTemplate.Build(
                    _urls.Base,
                    message.Title,
                    new[] { $"Salam, <strong>{EmailTemplate.Encode(a.FullName)}</strong>!" }.Concat(paragraphs),
                    buttonText: message.Link is null ? null : message.ButtonText ?? "Portalda bax",
                    buttonUrl: message.Link is null ? null : _urls.Absolute(message.Link),
                    notification: email == NotificationEmail.IfEnabled),
                "Notification:" + message.Type)).ToList();

            await _outbox.EnqueueEmailsAsync(emails, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Bildiriş məktubları növbəyə düşmədi: {Type} «{Title}»", message.Type, message.Title);
        }
    }

    public async Task NotifyAdminsAsync(NotificationMessage message, CancellationToken ct = default)
    {
        var adminIds = await (
            from userRole in _db.UserRoles
            join role in _db.Roles on userRole.RoleId equals role.Id
            where role.Name == Roles.Admin
            select userRole.UserId).Distinct().ToListAsync(ct);

        await NotifyAsync(adminIds, message, NotificationEmail.None, ct);
    }

    public Task<List<Guid>> GroupStudentsAsync(int groupId, CancellationToken ct = default) =>
        _db.Users
            .Where(u => u.GroupId == groupId && u.Approval == AccountApproval.Approved && !u.IsBlocked)
            .Select(u => u.Id)
            .ToListAsync(ct);

    public async Task<NotificationListDto> ListAsync(Guid userId, int limit, int offset, CancellationToken ct = default)
    {
        limit = limit <= 0 ? DefaultLimit : Math.Min(limit, MaxLimit);
        offset = Math.Max(0, offset);

        var items = await _db.Notifications
            .AsNoTracking()
            .Where(n => n.UserId == userId)
            .OrderByDescending(n => n.CreatedAt).ThenByDescending(n => n.Id)
            .Skip(offset)
            .Take(limit + 1)
            .Select(n => new NotificationDto
            {
                Id = n.Id,
                Type = n.Type,
                Title = n.Title,
                Message = n.Message,
                Link = n.Link,
                IsRead = n.IsRead,
                CreatedAt = n.CreatedAt
            })
            .ToListAsync(ct);

        return new NotificationListDto
        {
            Items = items.Take(limit).ToList(),
            HasMore = items.Count > limit,
            UnreadCount = await CountUnreadAsync(userId, ct)
        };
    }

    public Task<int> CountUnreadAsync(Guid userId, CancellationToken ct = default) =>
        _db.Notifications.CountAsync(n => n.UserId == userId && !n.IsRead, ct);

    public async Task<int> MarkReadAsync(Guid userId, int notificationId, CancellationToken ct = default)
    {
        // Başqasının bildirişinə toxunmaq olmur: şərt UserId-ni də yoxlayır.
        await _db.Notifications
            .Where(n => n.Id == notificationId && n.UserId == userId && !n.IsRead)
            .ExecuteUpdateAsync(s => s.SetProperty(n => n.IsRead, true), ct);
        return await CountUnreadAsync(userId, ct);
    }

    public Task MarkAllReadAsync(Guid userId, CancellationToken ct = default) =>
        _db.Notifications
            .Where(n => n.UserId == userId && !n.IsRead)
            .ExecuteUpdateAsync(s => s.SetProperty(n => n.IsRead, true), ct);

    private static string Truncate(string value, int max)
    {
        value = value.Trim();
        return value.Length <= max ? value : value[..(max - 1)] + "…";
    }
}
