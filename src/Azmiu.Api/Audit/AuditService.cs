using System.Security.Claims;
using Azmiu.Api.Auth;
using Azmiu.Api.Data;
using Azmiu.Api.Entities;
using Azmiu.Shared.Dtos;
using Azmiu.Shared.Dtos.Admin;
using Microsoft.EntityFrameworkCore;

namespace Azmiu.Api.Audit;

/// <summary>
/// Qeydlər əməliyyatın öz <c>SaveChanges</c>-indən SONRA yazılır: audit uğursuz olsa belə əməliyyat geri dönmür,
/// eyni zamanda yarımçıq dəyişikliklər audit yazısı ilə birlikdə commit olunmur.
/// </summary>
public class AuditService : IAuditService
{
    private const int MaxPageSize = 100;

    private readonly AppDbContext _db;
    private readonly IHttpContextAccessor _http;
    private readonly ILogger<AuditService> _logger;

    public AuditService(AppDbContext db, IHttpContextAccessor http, ILogger<AuditService> logger)
    {
        _db = db;
        _http = http;
        _logger = logger;
    }

    public Task LogAsync(string action, string? entityType = null, string? entityId = null, string? details = null, CancellationToken ct = default)
    {
        var user = _http.HttpContext?.User;
        Guid? actorId = Guid.TryParse(user?.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;
        var actorName = user?.FindFirstValue(ClaimTypes.Name)
                        ?? user?.FindFirstValue(ClaimTypes.Email)
                        ?? user?.Identity?.Name
                        ?? "Sistem";

        return LogForAsync(actorId, actorName, action, entityType, entityId, details, ct);
    }

    public async Task LogForAsync(Guid? actorId, string actorName, string action, string? entityType = null, string? entityId = null, string? details = null, CancellationToken ct = default)
    {
        var entry = new AuditLog
        {
            ActorId = actorId,
            ActorName = Trim(actorName, 150) ?? "Sistem",
            ActorRole = Trim(ResolveRole(), 30),
            IpAddress = Trim(ResolveIp(), 64),
            Action = Trim(action, 100) ?? string.Empty,
            EntityType = Trim(entityType, 60),
            EntityId = Trim(entityId, 60),
            Details = Trim(details, 500),
            CreatedAt = DateTime.UtcNow
        };

        try
        {
            _db.AuditLogs.Add(entry);
            await _db.SaveChangesAsync(ct);
        }
        catch (Exception ex)
        {
            // İz saxlaya bilmədik — əməliyyatın özü artıq uğurla bitib, ona görə xəta yuxarı ötürülmür.
            _db.Entry(entry).State = EntityState.Detached;
            _logger.LogWarning(ex, "Audit qeydi yazıla bilmədi: {Action}", action);
        }
    }

    public async Task<PagedResult<AuditLogDto>> QueryAsync(int page, int pageSize, string? action = null, CancellationToken ct = default)
    {
        page = page < 1 ? 1 : page;
        pageSize = Math.Clamp(pageSize <= 0 ? 20 : pageSize, 1, MaxPageSize);

        var query = _db.AuditLogs.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(action))
            query = query.Where(a => a.Action == action);

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(a => a.CreatedAt).ThenByDescending(a => a.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(a => new AuditLogDto
            {
                Id = a.Id,
                ActorId = a.ActorId,
                ActorName = a.ActorName,
                ActorRole = a.ActorRole,
                IpAddress = a.IpAddress,
                Action = a.Action,
                EntityType = a.EntityType,
                EntityId = a.EntityId,
                Details = a.Details,
                CreatedAt = a.CreatedAt
            })
            .ToListAsync(ct);

        return new PagedResult<AuditLogDto> { Items = items, Page = page, PageSize = pageSize, TotalCount = total };
    }

    private string? ResolveRole()
    {
        var user = _http.HttpContext?.User;
        if (user is null)
            return null;

        return user.IsInRole(Roles.Admin) ? Roles.Admin
            : user.Identity?.IsAuthenticated == true ? Roles.Student
            : null;
    }

    private string? ResolveIp()
    {
        // Container Apps arxasında real IP yalnız forwarded başlıqda gəlir (UseForwardedHeaders onu artıq emal edib).
        var context = _http.HttpContext;
        if (context is null)
            return null;

        var forwarded = context.Request.Headers["X-Forwarded-For"].FirstOrDefault();
        return !string.IsNullOrWhiteSpace(forwarded)
            ? forwarded.Split(',')[0].Trim()
            : context.Connection.RemoteIpAddress?.ToString();
    }

    private static string? Trim(string? value, int max) =>
        value is null ? null : value.Length <= max ? value : value[..max];
}
