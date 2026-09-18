using System.Security.Claims;
using Azmiu.Api.Notifications;
using Azmiu.Shared.Dtos.Notifications;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Azmiu.Api.Controllers;

[ApiController]
[Route("api/notifications")]
[Authorize]
public class NotificationsController : ControllerBase
{
    private readonly INotificationService _notifications;

    public NotificationsController(INotificationService notifications) => _notifications = notifications;

    private Guid UserId => Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : Guid.Empty;

    [HttpGet]
    public async Task<ActionResult<NotificationListDto>> List([FromQuery] int limit = NotificationService.DefaultLimit, [FromQuery] int offset = 0, CancellationToken ct = default) =>
        Ok(await _notifications.ListAsync(UserId, limit, offset, ct));

    /// <summary>Başlıqdakı zəngin sayı — hər səhifədə soruşulur, ona görə ayrıca və yüngüldür.</summary>
    [HttpGet("unread-count")]
    public async Task<ActionResult<int>> UnreadCount(CancellationToken ct) =>
        Ok(await _notifications.CountUnreadAsync(UserId, ct));

    [HttpPost("{id:int}/read")]
    public async Task<ActionResult<int>> MarkRead(int id, CancellationToken ct) =>
        Ok(await _notifications.MarkReadAsync(UserId, id, ct));

    [HttpPost("read-all")]
    public async Task<ActionResult> MarkAllRead(CancellationToken ct)
    {
        await _notifications.MarkAllReadAsync(UserId, ct);
        return NoContent();
    }
}
