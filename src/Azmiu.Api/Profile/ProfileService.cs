using Azmiu.Api.Audit;
using Azmiu.Api.Auth;
using Azmiu.Api.Common;
using Azmiu.Api.Data;
using Azmiu.Api.Email;
using Azmiu.Api.Entities;
using Azmiu.Api.Hosting;
using Azmiu.Api.Notifications;
using Azmiu.Api.Outbox;
using Azmiu.Shared.Academic;
using Azmiu.Shared.Dtos.Admin;
using Azmiu.Shared.Dtos.Auth;
using Azmiu.Shared.Dtos.Notifications;
using Azmiu.Shared.Dtos.Profile;
using Azmiu.Shared.Enums;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Azmiu.Api.Profile;

public interface IProfileService
{
    Task<ProfileDto?> GetAsync(Guid userId, CancellationToken ct = default);
    Task<ServiceResult<ProfileDto>> UpdateAsync(Guid userId, UpdateProfileRequest request, CancellationToken ct = default);

    /// <summary>Uğurda bütün köhnə sessiyalar ləğv olunur və cari sessiya üçün yeni tokenlər qaytarılır.</summary>
    Task<ServiceResult<AuthResponse>> ChangePasswordAsync(Guid userId, ChangePasswordRequest request, string? ip, CancellationToken ct = default);

    Task<ServiceResult<bool>> RequestEmailChangeAsync(Guid userId, ChangeEmailRequest request, CancellationToken ct = default);
    Task<ServiceResult<bool>> ConfirmEmailChangeAsync(ConfirmEmailChangeRequest request, string? ip, CancellationToken ct = default);
    Task<ServiceResult<bool>> DeleteAccountAsync(Guid userId, DeleteAccountRequest request, CancellationToken ct = default);
    Task<ServiceResult<GroupChangeRequestDto>> RequestGroupChangeAsync(Guid userId, CreateGroupChangeRequest request, CancellationToken ct = default);
    Task<ServiceResult<bool>> CancelGroupChangeAsync(Guid userId, CancellationToken ct = default);
}

public class ProfileService : IProfileService
{
    private const string WrongPassword = "Şifrə yanlışdır.";
    private const string LockedOut = "Çox sayda uğursuz cəhd. 15 dəqiqədən sonra yenidən yoxlayın.";

    private readonly AppDbContext _db;
    private readonly UserManager<ApplicationUser> _users;
    private readonly IAuthService _auth;
    private readonly IRefreshTokenService _refreshTokens;
    private readonly IAccountRemoval _removal;
    private readonly INotificationService _notifications;
    private readonly IOutboxWriter _outbox;
    private readonly IAuditService _audit;
    private readonly PortalUrls _urls;
    private readonly IConfiguration _configuration;

    public ProfileService(
        AppDbContext db,
        UserManager<ApplicationUser> users,
        IAuthService auth,
        IRefreshTokenService refreshTokens,
        IAccountRemoval removal,
        INotificationService notifications,
        IOutboxWriter outbox,
        IAuditService audit,
        PortalUrls urls,
        IConfiguration configuration)
    {
        _db = db;
        _users = users;
        _auth = auth;
        _refreshTokens = refreshTokens;
        _removal = removal;
        _notifications = notifications;
        _outbox = outbox;
        _audit = audit;
        _urls = urls;
        _configuration = configuration;
    }

    public async Task<ProfileDto?> GetAsync(Guid userId, CancellationToken ct = default)
    {
        var user = await _db.Users.AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => new
            {
                u.Id, u.FullName, u.Email, u.PhoneNumber, u.GroupId, u.Approval, u.EmailNotifications, u.CreatedAt,
                GroupCode = u.Group != null ? u.Group.Code : null,
                GroupCourse = u.Group != null ? (int?)u.Group.Course : null,
                FacultyName = u.Group != null ? u.Group.Faculty!.Name : null
            })
            .FirstOrDefaultAsync(ct);
        if (user is null)
            return null;

        var roles = await (
            from userRole in _db.UserRoles
            join role in _db.Roles on userRole.RoleId equals role.Id
            where userRole.UserId == userId
            select role.Name!).ToListAsync(ct);

        return new ProfileDto
        {
            Id = user.Id,
            FullName = user.FullName,
            Email = user.Email ?? string.Empty,
            Phone = user.PhoneNumber,
            Roles = roles,
            GroupId = user.GroupId,
            GroupCode = user.GroupCode,
            GroupCourse = user.GroupCourse,
            FacultyName = user.FacultyName,
            Approval = user.Approval,
            EmailNotifications = user.EmailNotifications,
            CreatedAt = user.CreatedAt,
            PendingGroupRequest = await GroupRequestQuery()
                .Where(r => r.UserId == userId && r.Status == RequestStatus.Pending)
                .FirstOrDefaultAsync(ct)
        };
    }

    public async Task<ServiceResult<ProfileDto>> UpdateAsync(Guid userId, UpdateProfileRequest request, CancellationToken ct = default)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId, ct);
        if (user is null)
            return ServiceResult<ProfileDto>.NotFound("Hesab tapılmadı.");

        var phone = RegisterRequest.NormalizePhone(request.Phone);
        if (phone.Length > 0 && !RegisterRequest.IsValidAzPhone(phone))
            return ServiceResult<ProfileDto>.Invalid(RegisterRequest.PhoneFormatError);

        user.FullName = request.FullName.Trim();
        user.PhoneNumber = phone.Length > 0 ? RegisterRequest.ToInternationalPhone(phone) : null;
        user.EmailNotifications = request.EmailNotifications;
        await _db.SaveChangesAsync(ct);

        return ServiceResult<ProfileDto>.Ok((await GetAsync(userId, ct))!);
    }

    public async Task<ServiceResult<AuthResponse>> ChangePasswordAsync(Guid userId, ChangePasswordRequest request, string? ip, CancellationToken ct = default)
    {
        var user = await _users.FindByIdAsync(userId.ToString());
        if (user is null)
            return ServiceResult<AuthResponse>.NotFound("Hesab tapılmadı.");

        if (string.Equals(request.CurrentPassword, request.NewPassword, StringComparison.Ordinal))
            return ServiceResult<AuthResponse>.Invalid("Yeni şifrə cari şifrədən fərqli olmalıdır.");

        if (await CheckPasswordAsync(user, request.CurrentPassword) is { } error)
            return ServiceResult<AuthResponse>.Invalid(error);

        var changed = await _users.ChangePasswordAsync(user, request.CurrentPassword, request.NewPassword);
        if (!changed.Succeeded)
            return ServiceResult<AuthResponse>.Invalid(string.Join(" ", changed.Errors.Select(AuthService.TranslateIdentityError)));

        // Başqa cihazlardakı sessiyalar bağlanır; bu sessiya yeni tokenlərlə davam edir.
        await _refreshTokens.RevokeAllForUserAsync(user.Id, ip, "Şifrə dəyişdirildi.", ct);
        var session = await _auth.IssueSessionAsync(user, ip, ct);

        await _audit.LogAsync(AuditActions.PasswordChanged, "User", user.Id.ToString(), user.Email, ct);
        await SendSecurityEmailAsync(user.Email, user.FullName, "Şifrəniz dəyişdirildi", new[]
        {
            $"Hesabınızın şifrəsi {AzClock.Now:dd.MM.yyyy HH:mm} (Bakı vaxtı) profil səhifəsindən dəyişdirildi. Başqa cihazlardakı sessiyalar bağlandı.",
            "<strong>Bu siz deyildinizsə:</strong> dərhal «Şifrəni unutdum» ilə şifrəni sıfırlayın və tədris şöbəsinə məlumat verin."
        }, "Şifrəni sıfırla", "/forgot-password", "PasswordChanged", ct);

        return ServiceResult<AuthResponse>.Ok(session);
    }

    /// <summary>
    /// Yeni ünvana təsdiq linki gedir; ünvan link açılana qədər dəyişmir. Ünvan başqa hesabda olsa da cavab eynidir
    /// (hansı e-poçtların qeydiyyatda olduğu bu yolla öyrənilməsin) — sadəcə link getmir.
    /// </summary>
    public async Task<ServiceResult<bool>> RequestEmailChangeAsync(Guid userId, ChangeEmailRequest request, CancellationToken ct = default)
    {
        var user = await _users.FindByIdAsync(userId.ToString());
        if (user is null)
            return ServiceResult<bool>.NotFound("Hesab tapılmadı.");

        if (await CheckPasswordAsync(user, request.Password) is { } error)
            return ServiceResult<bool>.Invalid(error);

        var newEmail = request.NewEmail.Trim();
        if (string.Equals(newEmail, user.Email, StringComparison.OrdinalIgnoreCase))
            return ServiceResult<bool>.Invalid("Bu, hazırkı e-poçt ünvanınızdır.");

        var allowed = _users.Options.User.AllowedUserNameCharacters;
        if (!string.IsNullOrEmpty(allowed) && newEmail.Any(c => !allowed.Contains(c)))
            return ServiceResult<bool>.Invalid("E-poçt ünvanında icazə verilməyən simvol var.");

        if (await _users.FindByEmailAsync(newEmail) is not null)
            return ServiceResult<bool>.Ok(true);

        var token = await _users.GenerateChangeEmailTokenAsync(user, newEmail);
        var link = $"/confirm-email-change?userId={user.Id}&email={Uri.EscapeDataString(newEmail)}&token={AuthService.EncodeToken(token)}";

        await SendSecurityEmailAsync(newEmail, user.FullName, "Yeni e-poçt ünvanınızı təsdiqləyin", new[]
        {
            "AZMİU Tələbə Portalındakı hesabınızın e-poçtunu bu ünvana dəyişmək istədiniz. Dəyişiklik aşağıdakı düymə ilə təsdiqləndikdən sonra qüvvəyə minir.",
            "Təsdiqdən sonra bütün cihazlardakı sessiyalar bağlanacaq — yeni ünvanla yenidən daxil olun."
        }, "E-poçtu təsdiqlə", link, "EmailChange", ct);

        await SendSecurityEmailAsync(user.Email, user.FullName, "E-poçt dəyişikliyi istənildi", new[]
        {
            $"Hesabınızın e-poçtunu <strong>{EmailTemplate.Encode(newEmail)}</strong> ünvanına dəyişmək üçün təsdiq linki göndərildi.",
            "<strong>Bu siz deyildinizsə:</strong> linki açmayın, dərhal şifrənizi dəyişin və tədris şöbəsinə məlumat verin."
        }, null, null, "EmailChangeNotice", ct);

        return ServiceResult<bool>.Ok(true);
    }

    public async Task<ServiceResult<bool>> ConfirmEmailChangeAsync(ConfirmEmailChangeRequest request, string? ip, CancellationToken ct = default)
    {
        const string invalid = "Təsdiq linki etibarsızdır və ya vaxtı bitib. Profildən yenidən istəyin.";

        var user = await _users.FindByIdAsync(request.UserId.ToString());
        if (user is null || !AuthService.TryDecodeToken(request.Token, out var token))
            return ServiceResult<bool>.Invalid(invalid);

        var newEmail = request.Email.Trim();
        if (await _users.FindByEmailAsync(newEmail) is { } owner && owner.Id != user.Id)
            return ServiceResult<bool>.Invalid("Bu e-poçt ilə artıq başqa hesab var.");

        var oldEmail = user.Email;
        var changed = await _users.ChangeEmailAsync(user, newEmail, token);
        if (!changed.Succeeded)
        {
            // Link ikinci dəfə açılıb (e-poçt proqramının link yoxlayıcısı, ikiqat klik): dəyişiklik artıq edilib, token isə
            // birinci istifadədə security stamp ilə birlikdə etibarsız olub — istifadəçi yalandan «alınmadı» görməsin.
            return await AlreadyChangedAsync(user, newEmail, ct) ? ServiceResult<bool>.Ok(true) : ServiceResult<bool>.Invalid(invalid);
        }

        await _users.SetUserNameAsync(user, newEmail);

        // Universitet ünvanı tələbəliyi sübut edir — təsdiq gözləyən hesab özü açılır.
        if (user.Approval == AccountApproval.Pending && AuthService.IsTrustedEmail(newEmail, _configuration))
        {
            user.Approval = AccountApproval.Approved;
            user.ApprovedAt = DateTime.UtcNow;
            await _users.UpdateAsync(user);
        }

        await _refreshTokens.RevokeAllForUserAsync(user.Id, ip, "E-poçt dəyişdirildi.", ct);
        await _audit.LogForAsync(user.Id, newEmail, AuditActions.EmailChanged, "User", user.Id.ToString(), $"{oldEmail} → {newEmail}", ct);

        await SendSecurityEmailAsync(oldEmail, user.FullName, "E-poçt ünvanınız dəyişdirildi", new[]
        {
            $"Hesabınızın e-poçtu {AzClock.Now:dd.MM.yyyy HH:mm} (Bakı vaxtı) <strong>{EmailTemplate.Encode(newEmail)}</strong> ünvanına dəyişdirildi. Bu ünvana artıq məktub gəlməyəcək.",
            "<strong>Bu siz deyildinizsə:</strong> dərhal tədris şöbəsinə müraciət edin."
        }, null, null, "EmailChanged", ct);

        return ServiceResult<bool>.Ok(true);
    }

    /// <summary>
    /// E-poçt artıq bu ünvandır və son sutkada (linkin ömrü) məhz bu dəyişikliklə dəyişdirilib. Yalnız onda təkrar açılış
    /// uğur sayılır — istifadəçi id-si elanlarda görünür, ona görə «bu id-nin e-poçtu X-dir» sualına cavab verilməməlidir.
    /// </summary>
    private async Task<bool> AlreadyChangedAsync(ApplicationUser user, string newEmail, CancellationToken ct)
    {
        if (!string.Equals(user.Email, newEmail, StringComparison.OrdinalIgnoreCase))
            return false;

        var since = DateTime.UtcNow.AddDays(-1);
        var userId = user.Id.ToString();
        var details = await _db.AuditLogs.AsNoTracking()
            .Where(a => a.Action == AuditActions.EmailChanged && a.EntityId == userId && a.CreatedAt >= since)
            .Select(a => a.Details)
            .ToListAsync(ct);
        return details.Any(d => d is not null && d.EndsWith("→ " + newEmail, StringComparison.OrdinalIgnoreCase));
    }

    public async Task<ServiceResult<bool>> DeleteAccountAsync(Guid userId, DeleteAccountRequest request, CancellationToken ct = default)
    {
        var confirmation = (request.Confirmation ?? string.Empty).Trim();
        if (!string.Equals(confirmation, DeleteAccountRequest.ConfirmationWord, StringComparison.Ordinal) &&
            !string.Equals(confirmation.ToUpperInvariant(), "SIL", StringComparison.Ordinal))
            return ServiceResult<bool>.Invalid($"Təsdiq üçün {DeleteAccountRequest.ConfirmationWord} yazın.");

        var user = await _users.FindByIdAsync(userId.ToString());
        if (user is null)
            return ServiceResult<bool>.NotFound("Hesab tapılmadı.");

        if (await _users.IsInRoleAsync(user, Roles.Admin))
            return ServiceResult<bool>.Invalid("Admin hesabı bu yolla silinmir — əvvəlcə başqa admin sizin admin hüququnuzu götürməlidir.");

        if (await CheckPasswordAsync(user, request.Password) is { } error)
            return ServiceResult<bool>.Invalid(error);

        var (email, name) = (user.Email, user.FullName);
        var removed = await _removal.RemoveAsync(user, ct);
        if (!removed.Succeeded)
            return removed;

        await _audit.LogForAsync(userId, email ?? name, AuditActions.AccountDeleted, "User", userId.ToString(), $"{email} (özü sildi)", ct);
        await SendSecurityEmailAsync(email, name, "Hesabınız silindi", new[]
        {
            "AZMİU Tələbə Portalındakı hesabınız və ona bağlı məlumatlar (elanlar, sərbəst işlər, bildirişlər) sizin istəyinizlə silindi.",
            "Yenidən istifadə etmək üçün təzədən qeydiyyatdan keçə bilərsiniz."
        }, null, null, "AccountDeleted", ct);

        return ServiceResult<bool>.Ok(true);
    }

    public async Task<ServiceResult<GroupChangeRequestDto>> RequestGroupChangeAsync(Guid userId, CreateGroupChangeRequest request, CancellationToken ct = default)
    {
        var user = await _db.Users.Include(u => u.Group).FirstOrDefaultAsync(u => u.Id == userId, ct);
        if (user is null)
            return ServiceResult<GroupChangeRequestDto>.NotFound("Hesab tapılmadı.");

        if (!await _users.IsInRoleAsync(user, Roles.Student))
            return ServiceResult<GroupChangeRequestDto>.Forbidden("Qrup yalnız tələbə hesabı üçündür.");
        if (user.Approval == AccountApproval.Pending)
            return ServiceResult<GroupChangeRequestDto>.Invalid("Hesabınız hələ təsdiqlənməyib — qrupu təsdiq zamanı tədris şöbəsi yoxlayır.");
        if (user.GroupId is null)
            return ServiceResult<GroupChangeRequestDto>.Invalid("Qrupunuz yoxdur — onu «Qrupunu seç» səhifəsində özünüz seçə bilərsiniz.");
        if (user.GroupId == request.GroupId)
            return ServiceResult<GroupChangeRequestDto>.Invalid("Siz artıq bu qrupdasınız.");

        var target = await _db.Groups.AsNoTracking().FirstOrDefaultAsync(g => g.Id == request.GroupId, ct);
        if (target is null)
            return ServiceResult<GroupChangeRequestDto>.Invalid("Qrup tapılmadı.");

        if (await _db.GroupChangeRequests.AnyAsync(r => r.UserId == userId && r.Status == RequestStatus.Pending, ct))
            return ServiceResult<GroupChangeRequestDto>.Invalid("Gözləyən sorğunuz var — əvvəlcə onu ləğv edin.");

        var entity = new GroupChangeRequest
        {
            UserId = userId,
            FromGroupCode = user.Group?.Code,
            ToGroupId = target.Id,
            Reason = string.IsNullOrWhiteSpace(request.Reason) ? null : request.Reason.Trim(),
            Status = RequestStatus.Pending
        };
        _db.GroupChangeRequests.Add(entity);
        await _db.SaveChangesAsync(ct);

        await _notifications.NotifyAdminsAsync(new NotificationMessage(
            NotificationTypes.GroupRequest,
            "Qrup dəyişmə sorğusu",
            $"{user.FullName}: {entity.FromGroupCode} → {target.Code}",
            "/admin?tab=users"), ct);

        return ServiceResult<GroupChangeRequestDto>.Ok((await GroupRequestQuery().FirstAsync(r => r.Id == entity.Id, ct)));
    }

    public async Task<ServiceResult<bool>> CancelGroupChangeAsync(Guid userId, CancellationToken ct = default)
    {
        var removed = await _db.GroupChangeRequests
            .Where(r => r.UserId == userId && r.Status == RequestStatus.Pending)
            .ExecuteDeleteAsync(ct);

        return removed > 0 ? ServiceResult<bool>.Ok(true) : ServiceResult<bool>.NotFound("Gözləyən sorğu yoxdur.");
    }

    /// <summary>Qrup sorğusunun görünüşü — admin siyahısı da bunu işlədir.</summary>
    internal IQueryable<GroupChangeRequestDto> GroupRequestQuery() => GroupRequests.Project(_db.GroupChangeRequests.AsNoTracking());

    /// <summary>
    /// Şifrə tələb edən əməliyyatlarda yanlış şifrə girişdəki kimi sayılır: 5 səhvdən sonra 15 dəqiqəlik kilid.
    /// Əks halda oğurlanmış sessiya ilə şifrəni limitsiz təxmin etmək olardı.
    /// </summary>
    private async Task<string?> CheckPasswordAsync(ApplicationUser user, string password)
    {
        if (await _users.IsLockedOutAsync(user))
            return LockedOut;

        if (await _users.CheckPasswordAsync(user, password))
            return null;

        await _users.AccessFailedAsync(user);
        return await _users.IsLockedOutAsync(user) ? LockedOut : WrongPassword;
    }

    /// <summary>Təhlükəsizlik məktubu — istifadəçinin bildiriş seçimindən asılı olmayaraq gedir.</summary>
    private Task SendSecurityEmailAsync(string? to, string name, string heading, IEnumerable<string> paragraphs,
        string? buttonText, string? buttonPath, string purpose, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(to))
            return Task.CompletedTask;

        var body = EmailTemplate.Build(
            _urls.Base,
            heading,
            new[] { $"Salam, <strong>{EmailTemplate.Encode(name)}</strong>!" }.Concat(paragraphs),
            buttonText: buttonText,
            buttonUrl: buttonPath is null ? null : _urls.Absolute(buttonPath));

        return _outbox.EnqueueEmailAsync(new EmailMessage(to, $"AZMİU — {heading.ToLowerInvariant()}", body, purpose), ct);
    }
}

/// <summary>Qrup sorğusunun DTO proyeksiyası (profil və admin paneli).</summary>
public static class GroupRequests
{
    public static IQueryable<GroupChangeRequestDto> Project(IQueryable<GroupChangeRequest> query) =>
        query.Select(r => new GroupChangeRequestDto
        {
            Id = r.Id,
            UserId = r.UserId,
            StudentName = r.User!.FullName,
            StudentEmail = r.User.Email ?? string.Empty,
            FromGroupCode = r.FromGroupCode,
            ToGroupId = r.ToGroupId,
            ToGroupCode = r.ToGroup!.Code,
            Reason = r.Reason,
            Status = r.Status,
            AdminNote = r.AdminNote,
            CreatedAt = r.CreatedAt,
            ResolvedAt = r.ResolvedAt
        });
}
