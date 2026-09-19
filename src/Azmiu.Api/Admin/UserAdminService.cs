using Azmiu.Api.Audit;
using Azmiu.Api.Auth;
using Azmiu.Api.Common;
using Azmiu.Api.Data;
using Azmiu.Api.Email;
using Azmiu.Api.Entities;
using Azmiu.Api.Hosting;
using Azmiu.Api.Notifications;
using Azmiu.Api.Outbox;
using Azmiu.Api.Profile;
using Azmiu.Shared.Dtos;
using Azmiu.Shared.Dtos.Admin;
using Azmiu.Shared.Dtos.Notifications;
using Azmiu.Shared.Dtos.Profile;
using Azmiu.Shared.Enums;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Azmiu.Api.Admin;

public interface IUserAdminService
{
    Task<PagedResult<AdminUserDto>> ListAsync(AdminUserQuery query, CancellationToken ct = default);
    Task<AdminOverviewDto> GetOverviewAsync(CancellationToken ct = default);
    Task<ServiceResult<int>> ApproveAsync(IReadOnlyCollection<Guid> userIds, CancellationToken ct = default);
    Task<ServiceResult<bool>> RejectAsync(Guid userId, string? note, CancellationToken ct = default);
    Task<ServiceResult<bool>> BlockAsync(Guid actorId, Guid userId, string reason, CancellationToken ct = default);
    Task<ServiceResult<bool>> UnblockAsync(Guid userId, CancellationToken ct = default);
    Task<ServiceResult<bool>> SetGroupAsync(Guid userId, int? groupId, CancellationToken ct = default);
    Task<ServiceResult<bool>> GrantAdminAsync(Guid userId, CancellationToken ct = default);
    Task<ServiceResult<bool>> RevokeAdminAsync(Guid actorId, Guid userId, CancellationToken ct = default);
    Task<List<GroupChangeRequestDto>> GetGroupRequestsAsync(RequestStatus? status, CancellationToken ct = default);
    Task<ServiceResult<bool>> ApproveGroupRequestAsync(Guid actorId, int requestId, CancellationToken ct = default);
    Task<ServiceResult<bool>> RejectGroupRequestAsync(Guid actorId, int requestId, string? note, CancellationToken ct = default);
}

public class UserAdminService : IUserAdminService
{
    private readonly AppDbContext _db;
    private readonly UserManager<ApplicationUser> _users;
    private readonly IRefreshTokenService _refreshTokens;
    private readonly IAccountRemoval _removal;
    private readonly INotificationService _notifications;
    private readonly IOutboxWriter _outbox;
    private readonly IAuditService _audit;
    private readonly BlockedUsers _blocked;
    private readonly PortalUrls _urls;

    public UserAdminService(
        AppDbContext db,
        UserManager<ApplicationUser> users,
        IRefreshTokenService refreshTokens,
        IAccountRemoval removal,
        INotificationService notifications,
        IOutboxWriter outbox,
        IAuditService audit,
        BlockedUsers blocked,
        PortalUrls urls)
    {
        _db = db;
        _users = users;
        _refreshTokens = refreshTokens;
        _removal = removal;
        _notifications = notifications;
        _outbox = outbox;
        _audit = audit;
        _blocked = blocked;
        _urls = urls;
    }

    public async Task<PagedResult<AdminUserDto>> ListAsync(AdminUserQuery query, CancellationToken ct = default)
    {
        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);

        var users = _db.Users.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(query.Role))
        {
            var role = query.Role.Trim();
            users = users.Where(u => _db.UserRoles.Any(ur => ur.UserId == u.Id && _db.Roles.Any(r => r.Id == ur.RoleId && r.Name == role)));
        }

        if (query.GroupId is { } groupId)
            users = users.Where(u => u.GroupId == groupId);

        users = query.Filter switch
        {
            AdminUserFilter.Pending => users.Where(u => u.Approval == AccountApproval.Pending),
            AdminUserFilter.Blocked => users.Where(u => u.IsBlocked),
            _ => users
        };

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLower();
            users = users.Where(u => u.FullName.ToLower().Contains(term) || u.Email!.ToLower().Contains(term));
        }

        var total = await users.CountAsync(ct);
        var items = await users
            .OrderBy(u => u.Approval == AccountApproval.Pending ? 0 : 1)
            .ThenByDescending(u => u.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(u => new AdminUserDto
            {
                Id = u.Id,
                FullName = u.FullName,
                Email = u.Email ?? string.Empty,
                Phone = u.PhoneNumber,
                GroupId = u.GroupId,
                GroupCode = u.Group != null ? u.Group.Code : null,
                Approval = u.Approval,
                EmailConfirmed = u.EmailConfirmed,
                IsBlocked = u.IsBlocked,
                BlockReason = u.BlockReason,
                CreatedAt = u.CreatedAt
            })
            .ToListAsync(ct);

        var ids = items.Select(i => i.Id).ToList();
        var roles = await (
            from userRole in _db.UserRoles
            join role in _db.Roles on userRole.RoleId equals role.Id
            where ids.Contains(userRole.UserId)
            select new { userRole.UserId, role.Name }).ToListAsync(ct);

        foreach (var item in items)
            item.Roles = roles.Where(r => r.UserId == item.Id).Select(r => r.Name!).OrderBy(r => r).ToList();

        return new PagedResult<AdminUserDto> { Items = items, Page = page, PageSize = pageSize, TotalCount = total };
    }

    public async Task<AdminOverviewDto> GetOverviewAsync(CancellationToken ct = default) => new()
    {
        PendingUsers = await _db.Users.CountAsync(u => u.Approval == AccountApproval.Pending && u.EmailConfirmed, ct),
        PendingGroupRequests = await _db.GroupChangeRequests.CountAsync(r => r.Status == RequestStatus.Pending, ct),
        OpenReports = await _db.AnnouncementReports.CountAsync(r => r.Status == ReportStatus.Open, ct),
        NewContactMessages = await _db.ContactMessages.CountAsync(m => m.Status == ContactStatus.New, ct)
    };

    public async Task<ServiceResult<int>> ApproveAsync(IReadOnlyCollection<Guid> userIds, CancellationToken ct = default)
    {
        var users = await _db.Users
            .Where(u => userIds.Contains(u.Id) && u.Approval == AccountApproval.Pending)
            .ToListAsync(ct);
        if (users.Count == 0)
            return ServiceResult<int>.Invalid("Təsdiq gözləyən hesab seçilməyib.");

        var now = DateTime.UtcNow;
        foreach (var user in users)
        {
            user.Approval = AccountApproval.Approved;
            user.ApprovedAt = now;
        }
        await _db.SaveChangesAsync(ct);

        foreach (var user in users)
            await _audit.LogAsync(AuditActions.UserApproved, "User", user.Id.ToString(), user.Email, ct);

        await _notifications.NotifyAsync(users.Select(u => u.Id).ToList(), new NotificationMessage(
            NotificationTypes.Account,
            "Hesabınız təsdiqləndi",
            "Tədris şöbəsi hesabınızı təsdiqlədi — bulud və elan yerləşdirmək artıq açıqdır.",
            "/cloud",
            "Buluda keç"), NotificationEmail.Always, ct);

        return ServiceResult<int>.Ok(users.Count);
    }

    /// <summary>Təsdiq gözləyən qeydiyyatın rəddi: hesab silinir, sahibinə səbəbi ilə məktub gedir.</summary>
    public async Task<ServiceResult<bool>> RejectAsync(Guid userId, string? note, CancellationToken ct = default)
    {
        var user = await _users.FindByIdAsync(userId.ToString());
        if (user is null)
            return ServiceResult<bool>.NotFound("Hesab tapılmadı.");
        if (user.Approval != AccountApproval.Pending)
            return ServiceResult<bool>.Invalid("Yalnız təsdiq gözləyən qeydiyyat rədd edilir. Təsdiqlənmiş hesabı bloklaya bilərsiniz.");

        var (email, name) = (user.Email, user.FullName);
        var removed = await _removal.RemoveAsync(user, ct);
        if (!removed.Succeeded)
            return removed;

        await _audit.LogAsync(AuditActions.UserRejected, "User", userId.ToString(),
            string.IsNullOrWhiteSpace(note) ? email : $"{email} · {note.Trim()}", ct);

        if (!string.IsNullOrWhiteSpace(email))
        {
            var paragraphs = new List<string>
            {
                $"Salam, <strong>{EmailTemplate.Encode(name)}</strong>!",
                "AZMİU Tələbə Portalındakı qeydiyyatınız tədris şöbəsi tərəfindən təsdiqlənmədi və hesab silindi."
            };
            if (!string.IsNullOrWhiteSpace(note))
                paragraphs.Add($"Səbəb: {EmailTemplate.Encode(note.Trim())}");
            paragraphs.Add("AZMİU tələbəsisinizsə, universitet e-poçtunuzla (@azmiu.edu.az) yenidən qeydiyyatdan keçin və ya tədris şöbəsinə müraciət edin.");

            await _outbox.EnqueueEmailAsync(new EmailMessage(email, "AZMİU — qeydiyyatınız təsdiqlənmədi",
                EmailTemplate.Build(_urls.Base, "Qeydiyyatınız təsdiqlənmədi", paragraphs), "RegistrationRejected"), ct);
        }

        return ServiceResult<bool>.Ok(true);
    }

    public async Task<ServiceResult<bool>> BlockAsync(Guid actorId, Guid userId, string reason, CancellationToken ct = default)
    {
        if (actorId == userId)
            return ServiceResult<bool>.Invalid("Öz hesabınızı bloklaya bilməzsiniz.");

        var user = await _users.FindByIdAsync(userId.ToString());
        if (user is null)
            return ServiceResult<bool>.NotFound("Hesab tapılmadı.");
        if (await _users.IsInRoleAsync(user, Roles.Admin))
            return ServiceResult<bool>.Invalid("Admin hesabı bloklanmır — əvvəlcə admin hüququnu götürün.");
        if (user.IsBlocked)
            return ServiceResult<bool>.Invalid("Hesab artıq bloklanıb.");

        user.IsBlocked = true;
        user.BlockReason = reason.Trim();
        user.BlockedAt = DateTime.UtcNow;
        await _users.UpdateAsync(user);
        await _users.UpdateSecurityStampAsync(user);
        await _refreshTokens.RevokeAllForUserAsync(user.Id, null, "Admin blokladı.", ct);
        _blocked.Forget(user.Id);

        await _audit.LogAsync(AuditActions.UserBlocked, "User", user.Id.ToString(), $"{user.Email} · {user.BlockReason}", ct);

        if (!string.IsNullOrWhiteSpace(user.Email))
        {
            await _outbox.EnqueueEmailAsync(new EmailMessage(user.Email, "AZMİU — hesabınız bloklandı",
                EmailTemplate.Build(_urls.Base, "Hesabınız bloklandı", new[]
                {
                    $"Salam, <strong>{EmailTemplate.Encode(user.FullName)}</strong>!",
                    $"AZMİU Tələbə Portalındakı hesabınız bloklandı. Səbəb: {EmailTemplate.Encode(user.BlockReason)}",
                    "Səhv olduğunu düşünürsünüzsə, tədris şöbəsinə müraciət edin."
                }), "UserBlocked"), ct);
        }

        return ServiceResult<bool>.Ok(true);
    }

    public async Task<ServiceResult<bool>> UnblockAsync(Guid userId, CancellationToken ct = default)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId, ct);
        if (user is null)
            return ServiceResult<bool>.NotFound("Hesab tapılmadı.");
        if (!user.IsBlocked)
            return ServiceResult<bool>.Invalid("Hesab bloklanmayıb.");

        user.IsBlocked = false;
        user.BlockReason = null;
        user.BlockedAt = null;
        await _db.SaveChangesAsync(ct);
        _blocked.Forget(user.Id);

        await _audit.LogAsync(AuditActions.UserUnblocked, "User", user.Id.ToString(), user.Email, ct);
        await _notifications.NotifyAsync(new[] { user.Id }, new NotificationMessage(
            NotificationTypes.Account, "Hesabınızın bloku götürüldü", "Portaldan yenidən tam istifadə edə bilərsiniz.", "/"),
            NotificationEmail.Always, ct);

        return ServiceResult<bool>.Ok(true);
    }

    public async Task<ServiceResult<bool>> SetGroupAsync(Guid userId, int? groupId, CancellationToken ct = default)
    {
        var user = await _users.FindByIdAsync(userId.ToString());
        if (user is null)
            return ServiceResult<bool>.NotFound("Hesab tapılmadı.");
        if (!await _users.IsInRoleAsync(user, Roles.Student))
            return ServiceResult<bool>.Invalid("Qrup yalnız tələbə hesabına təyin olunur.");

        string? code = null;
        if (groupId is { } id)
        {
            code = await _db.Groups.Where(g => g.Id == id).Select(g => g.Code).FirstOrDefaultAsync(ct);
            if (code is null)
                return ServiceResult<bool>.Invalid("Qrup tapılmadı.");
        }

        user.GroupId = groupId;
        await _users.UpdateAsync(user);

        // Admin qrupu özü dəyişibsə, tələbənin gözləyən sorğusu mənasını itirir.
        await _db.GroupChangeRequests
            .Where(r => r.UserId == userId && r.Status == RequestStatus.Pending)
            .ExecuteUpdateAsync(s => s
                .SetProperty(r => r.Status, r => r.ToGroupId == groupId ? RequestStatus.Approved : RequestStatus.Rejected)
                .SetProperty(r => r.AdminNote, "Qrupu tədris şöbəsi birbaşa dəyişdi.")
                .SetProperty(r => r.ResolvedAt, DateTime.UtcNow), ct);

        await _audit.LogAsync(AuditActions.UserGroupChanged, "User", user.Id.ToString(), $"{user.Email} → {code ?? "qrupsuz"}", ct);
        await _notifications.NotifyAsync(new[] { user.Id }, new NotificationMessage(
            NotificationTypes.GroupRequest,
            "Qrupunuz dəyişdirildi",
            code is null ? "Tədris şöbəsi sizi qrupdan çıxardı — qrupunuzu yenidən seçin." : $"Tədris şöbəsi sizi {code} qrupuna keçirdi.",
            code is null ? "/choose-group" : "/schedule"), NotificationEmail.None, ct);

        return ServiceResult<bool>.Ok(true);
    }

    public async Task<ServiceResult<bool>> GrantAdminAsync(Guid userId, CancellationToken ct = default)
    {
        var user = await _users.FindByIdAsync(userId.ToString());
        if (user is null)
            return ServiceResult<bool>.NotFound("Hesab tapılmadı.");
        if (await _users.IsInRoleAsync(user, Roles.Admin))
            return ServiceResult<bool>.Invalid("Bu hesab artıq admindir.");
        if (user.IsBlocked || !user.EmailConfirmed || user.Approval != AccountApproval.Approved)
            return ServiceResult<bool>.Invalid("Admin hüququ yalnız təsdiqlənmiş, bloklanmamış hesaba verilir.");

        var added = await _users.AddToRoleAsync(user, Roles.Admin);
        if (!added.Succeeded)
            return ServiceResult<bool>.Invalid("Rol verilmədi.");

        // Yeni rol access tokenə növbəti girişdə düşür — köhnə sessiyalar bağlanır ki, gözləmək lazım olmasın.
        await _refreshTokens.RevokeAllForUserAsync(user.Id, null, "Rol dəyişdi.", ct);
        await _audit.LogAsync(AuditActions.AdminGranted, "User", user.Id.ToString(), user.Email, ct);
        await _notifications.NotifyAsync(new[] { user.Id }, new NotificationMessage(
            NotificationTypes.Account, "Sizə admin hüququ verildi", "Yenidən daxil olduqdan sonra başlıqda «Admin paneli» görünəcək.", "/admin"),
            NotificationEmail.Always, ct);

        return ServiceResult<bool>.Ok(true);
    }

    public async Task<ServiceResult<bool>> RevokeAdminAsync(Guid actorId, Guid userId, CancellationToken ct = default)
    {
        if (actorId == userId)
            return ServiceResult<bool>.Invalid("Öz admin hüququnuzu götürə bilməzsiniz — bunu başqa admin etməlidir.");

        var user = await _users.FindByIdAsync(userId.ToString());
        if (user is null)
            return ServiceResult<bool>.NotFound("Hesab tapılmadı.");
        if (!await _users.IsInRoleAsync(user, Roles.Admin))
            return ServiceResult<bool>.Invalid("Bu hesab admin deyil.");

        var admins = await _users.GetUsersInRoleAsync(Roles.Admin);
        if (admins.Count <= 1)
            return ServiceResult<bool>.Invalid("Son admin hüququnu itirə bilməz.");

        var removed = await _users.RemoveFromRoleAsync(user, Roles.Admin);
        if (!removed.Succeeded)
            return ServiceResult<bool>.Invalid("Rol götürülmədi.");

        await _refreshTokens.RevokeAllForUserAsync(user.Id, null, "Rol dəyişdi.", ct);
        await _audit.LogAsync(AuditActions.AdminRevoked, "User", user.Id.ToString(), user.Email, ct);
        return ServiceResult<bool>.Ok(true);
    }

    public Task<List<GroupChangeRequestDto>> GetGroupRequestsAsync(RequestStatus? status, CancellationToken ct = default)
    {
        var query = _db.GroupChangeRequests.AsNoTracking();
        if (status is { } value)
            query = query.Where(r => r.Status == value);

        return GroupRequests.Project(query.OrderByDescending(r => r.CreatedAt).Take(200)).ToListAsync(ct);
    }

    public async Task<ServiceResult<bool>> ApproveGroupRequestAsync(Guid actorId, int requestId, CancellationToken ct = default)
    {
        var request = await _db.GroupChangeRequests.Include(r => r.User).Include(r => r.ToGroup)
            .FirstOrDefaultAsync(r => r.Id == requestId, ct);
        if (request is null)
            return ServiceResult<bool>.NotFound("Sorğu tapılmadı.");
        if (request.Status != RequestStatus.Pending)
            return ServiceResult<bool>.Invalid("Bu sorğuya artıq baxılıb.");

        request.User!.GroupId = request.ToGroupId;
        request.Status = RequestStatus.Approved;
        request.ResolvedById = actorId;
        request.ResolvedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);

        await _audit.LogAsync(AuditActions.GroupRequestApproved, "GroupChangeRequest", requestId.ToString(),
            $"{request.User.Email}: {request.FromGroupCode} → {request.ToGroup!.Code}", ct);
        await _notifications.NotifyAsync(new[] { request.UserId }, new NotificationMessage(
            NotificationTypes.GroupRequest,
            "Qrup dəyişikliyi təsdiqləndi",
            $"Siz artıq {request.ToGroup.Code} qrupundasınız — cədvəl və bulud yeni qrupa görə açılır.",
            "/schedule",
            "Cədvələ bax"), NotificationEmail.Always, ct);

        return ServiceResult<bool>.Ok(true);
    }

    public async Task<ServiceResult<bool>> RejectGroupRequestAsync(Guid actorId, int requestId, string? note, CancellationToken ct = default)
    {
        var request = await _db.GroupChangeRequests.Include(r => r.User).Include(r => r.ToGroup)
            .FirstOrDefaultAsync(r => r.Id == requestId, ct);
        if (request is null)
            return ServiceResult<bool>.NotFound("Sorğu tapılmadı.");
        if (request.Status != RequestStatus.Pending)
            return ServiceResult<bool>.Invalid("Bu sorğuya artıq baxılıb.");

        request.Status = RequestStatus.Rejected;
        request.AdminNote = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        request.ResolvedById = actorId;
        request.ResolvedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);

        await _audit.LogAsync(AuditActions.GroupRequestRejected, "GroupChangeRequest", requestId.ToString(),
            $"{request.User!.Email}: → {request.ToGroup!.Code}" + (request.AdminNote is null ? string.Empty : $" · {request.AdminNote}"), ct);
        await _notifications.NotifyAsync(new[] { request.UserId }, new NotificationMessage(
            NotificationTypes.GroupRequest,
            "Qrup dəyişikliyi rədd edildi",
            request.AdminNote is null
                ? $"{request.ToGroup.Code} qrupuna keçid sorğunuz təsdiqlənmədi."
                : $"{request.ToGroup.Code} qrupuna keçid sorğunuz təsdiqlənmədi: {request.AdminNote}",
            "/profile"), NotificationEmail.Always, ct);

        return ServiceResult<bool>.Ok(true);
    }
}
