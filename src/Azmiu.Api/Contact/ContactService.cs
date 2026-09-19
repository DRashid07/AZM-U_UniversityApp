using Azmiu.Api.Common;
using Azmiu.Api.Data;
using Azmiu.Api.Entities;
using Azmiu.Api.Notifications;
using Azmiu.Shared;
using Azmiu.Shared.Dtos;
using Azmiu.Shared.Dtos.Contact;
using Azmiu.Shared.Dtos.Notifications;
using Azmiu.Shared.Enums;
using Microsoft.EntityFrameworkCore;

namespace Azmiu.Api.Contact;

public interface IContactService
{
    Task<ServiceResult<int>> CreateAsync(CreateContactMessageRequest request, Guid? userId, CancellationToken ct = default);
    Task<PagedResult<ContactMessageDto>> ListAsync(ContactStatus? status, int page, int pageSize, CancellationToken ct = default);
    Task<ServiceResult<bool>> MarkHandledAsync(int id, CancellationToken ct = default);
    Task<ServiceResult<bool>> DeleteAsync(int id, CancellationToken ct = default);
}

/// <summary>
/// Əlaqə formasının müraciətləri adminlərə gedir (zəng bildirişi). Cavab müraciətçinin e-poçtuna adminin öz
/// poçtundan yazılır — portal cavab məktubu göndərmir, ona görə formadan kiməsə məktub «atmaq» olmur.
/// </summary>
public class ContactService : IContactService
{
    /// <summary>Eyni e-poçtdan bir saatda ən çox bu qədər müraciət — formanı spam kanalına çevirməsinlər.</summary>
    public const int HourlyLimitPerEmail = 5;

    private readonly AppDbContext _db;
    private readonly INotificationService _notifications;

    public ContactService(AppDbContext db, INotificationService notifications)
    {
        _db = db;
        _notifications = notifications;
    }

    public async Task<ServiceResult<int>> CreateAsync(CreateContactMessageRequest request, Guid? userId, CancellationToken ct = default)
    {
        if (!Enum.IsDefined(request.Topic))
            return ServiceResult<int>.Invalid("Mövzunu seçin.");

        var email = request.Email.Trim().ToLowerInvariant();
        var since = DateTime.UtcNow.AddHours(-1);
        if (await _db.ContactMessages.CountAsync(m => m.Email == email && m.CreatedAt >= since, ct) >= HourlyLimitPerEmail)
            return ServiceResult<int>.Invalid("Bu ünvandan son bir saatda çox müraciət göndərilib. Bir az sonra yenidən yazın.");

        var message = new ContactMessage
        {
            Name = request.Name.Trim(),
            Email = email,
            Topic = request.Topic,
            Subject = request.Subject.Trim(),
            Body = request.Body.Trim(),
            UserId = userId,
            CreatedAt = DateTime.UtcNow
        };
        _db.ContactMessages.Add(message);
        await _db.SaveChangesAsync(ct);

        await _notifications.NotifyAdminsAsync(new NotificationMessage(
            NotificationTypes.Contact,
            $"Yeni müraciət: {message.Subject}",
            $"{Labels.Contact(message.Topic)} · {message.Name}",
            "/admin?tab=contact"), ct);

        return ServiceResult<int>.Ok(message.Id);
    }

    public async Task<PagedResult<ContactMessageDto>> ListAsync(ContactStatus? status, int page, int pageSize, CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 50);

        var query = _db.ContactMessages.AsNoTracking();
        if (status is { } s)
            query = query.Where(m => m.Status == s);

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderBy(m => m.Status)
            .ThenByDescending(m => m.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(m => new ContactMessageDto
            {
                Id = m.Id,
                Name = m.Name,
                Email = m.Email,
                Topic = m.Topic,
                Subject = m.Subject,
                Body = m.Body,
                FromAccount = m.UserId != null,
                GroupCode = m.User != null && m.User.Group != null ? m.User.Group.Code : null,
                Status = m.Status,
                CreatedAt = m.CreatedAt,
                HandledAt = m.HandledAt
            })
            .ToListAsync(ct);

        return new PagedResult<ContactMessageDto> { Items = items, Page = page, PageSize = pageSize, TotalCount = total };
    }

    public async Task<ServiceResult<bool>> MarkHandledAsync(int id, CancellationToken ct = default)
    {
        var message = await _db.ContactMessages.FirstOrDefaultAsync(m => m.Id == id, ct);
        if (message is null)
            return ServiceResult<bool>.NotFound("Müraciət tapılmadı.");

        if (message.Status != ContactStatus.Handled)
        {
            message.Status = ContactStatus.Handled;
            message.HandledAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(ct);
        }
        return ServiceResult<bool>.Ok(true);
    }

    public async Task<ServiceResult<bool>> DeleteAsync(int id, CancellationToken ct = default)
    {
        var deleted = await _db.ContactMessages.Where(m => m.Id == id).ExecuteDeleteAsync(ct);
        return deleted == 0 ? ServiceResult<bool>.NotFound("Müraciət tapılmadı.") : ServiceResult<bool>.Ok(true);
    }
}
