using System.Security.Cryptography;
using System.Text;
using Azmiu.Api.Data;
using Azmiu.Api.Email;
using Azmiu.Api.Entities;
using Azmiu.Api.Outbox;
using Azmiu.Shared.Academic;
using Azmiu.Shared.Dtos.Auth;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;

namespace Azmiu.Api.Auth;

public class AuthOperationResult
{
    public bool Succeeded { get; init; }
    public AuthResponse? Response { get; init; }
    public string? Error { get; init; }
    public IReadOnlyList<string> Errors { get; init; } = Array.Empty<string>();

    public static AuthOperationResult Ok(AuthResponse response) => new() { Succeeded = true, Response = response };

    public static AuthOperationResult Success() => new() { Succeeded = true };

    public static AuthOperationResult Fail(string error, IReadOnlyList<string>? errors = null) =>
        new() { Succeeded = false, Error = error, Errors = errors ?? Array.Empty<string>() };
}

public interface IAuthService
{
    Task<AuthOperationResult> RegisterAsync(RegisterRequest request, string? ip, CancellationToken ct = default);
    Task<AuthOperationResult> LoginAsync(LoginRequest request, string? ip, CancellationToken ct = default);
    Task<AuthOperationResult> RefreshAsync(string refreshToken, string? ip, CancellationToken ct = default);
    Task LogoutAsync(string refreshToken, string? ip, CancellationToken ct = default);
    Task<UserDto?> GetMeAsync(Guid userId, CancellationToken ct = default);
    Task<AuthOperationResult> ConfirmEmailAsync(Guid userId, string token, CancellationToken ct = default);
    Task ForgotPasswordAsync(string email, CancellationToken ct = default);
    Task<AuthOperationResult> ResetPasswordAsync(ResetPasswordRequest request, string? ip, CancellationToken ct = default);

    // Yalnız OutboxProcessor çağırır (tranzaksiya daxilində).
    Task CompleteRegistrationAsync(PendingRegistration registration, CancellationToken ct = default);
    Task IssuePasswordResetCodeAsync(string email, CancellationToken ct = default);
}

public class AuthService : IAuthService
{
    private const string InvalidCredentials = "E-poçt və ya şifrə yanlışdır.";
    private const string InvalidConfirmationLink = "Təsdiq linki etibarsızdır.";
    // Bütün kod xətaları üçün tək mesaj: "kod ləğv olundu" kimi fərqli cavab hesabın varlığını göstərərdi.
    private const string InvalidResetCode =
        "Kod yanlışdır və ya vaxtı bitib. 5 səhv cəhddən sonra kod ləğv olunur — belə halda yeni kod istəyin.";
    private const int MinFormFillSeconds = 3;

    private const string ResetCodeProvider = "Azmiu";
    private const string ResetCodeName = "PasswordResetCode";
    private const int ResetCodeLifetimeMinutes = 15;
    private const int ResetCodeMaxAttempts = 5;
    private const int ResetCodeCooldownSeconds = 60;

    private readonly UserManager<ApplicationUser> _userManager;
    private readonly AppDbContext _db;
    private readonly ITokenService _tokens;
    private readonly IRefreshTokenService _refreshTokens;
    private readonly IOutboxWriter _outbox;
    private readonly ITimeLimitedDataProtector _resetCodes;
    private readonly ILogger<AuthService> _logger;
    private readonly string _webBaseUrl;

    public AuthService(
        UserManager<ApplicationUser> userManager,
        AppDbContext db,
        ITokenService tokens,
        IRefreshTokenService refreshTokens,
        IOutboxWriter outbox,
        IDataProtectionProvider dataProtection,
        ILogger<AuthService> logger,
        IConfiguration configuration)
    {
        _userManager = userManager;
        _db = db;
        _tokens = tokens;
        _refreshTokens = refreshTokens;
        _outbox = outbox;
        _resetCodes = dataProtection.CreateProtector("Azmiu.PasswordResetCode.v1").ToTimeLimitedDataProtector();
        _logger = logger;

        var webBaseUrl = configuration["Web:BaseUrl"];
        _webBaseUrl = (string.IsNullOrWhiteSpace(webBaseUrl) ? "http://localhost:5387" : webBaseUrl).TrimEnd('/');
    }

    /// <summary>
    /// Uğurlu cavab sessiya açmır: hesab e-poçt təsdiqlənənə qədər girişə bağlıdır.
    /// Sorğu yalnız e-poçtdan asılı olmayan yoxlamaları edir, şifrəni heşləyir və outbox-a bir iş yazır —
    /// yeni və artıq qeydiyyatda olan e-poçt üçün cavab da, onun müddəti də eynidir.
    /// Hesabın yaradılması (və ya sahibinə xəbərdarlıq) <see cref="CompleteRegistrationAsync"/>-da olur.
    /// </summary>
    public async Task<AuthOperationResult> RegisterAsync(RegisterRequest request, string? ip, CancellationToken ct = default)
    {
        if (!string.IsNullOrWhiteSpace(request.Website))
            return AuthOperationResult.Fail("Qeydiyyat alınmadı.");

        if (request.FormLoadedAt is > 0)
        {
            var elapsed = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() - request.FormLoadedAt.Value;
            if (elapsed < MinFormFillSeconds * 1000)
                return AuthOperationResult.Fail("Form çox sürətli göndərildi. Yenidən cəhd edin.");
        }

        var phone = RegisterRequest.NormalizePhone(request.Phone);
        if (phone.Length > 0 && !RegisterRequest.IsValidAzPhone(phone))
            return AuthOperationResult.Fail(RegisterRequest.PhoneFormatError);

        if (!await _db.Groups.AnyAsync(g => g.Id == request.GroupId, ct))
            return AuthOperationResult.Fail("Seçilmiş qrup tapılmadı.");

        // CreateAsync arxa planda işləyir — orada istifadəçiyə qayıda bilməyəcək xətalar burada tutulur.
        // (E-poçtun təkrarlanması istisnadır: onu demək hesabın varlığını açardı.)
        var allowed = _userManager.Options.User.AllowedUserNameCharacters;
        if (!string.IsNullOrEmpty(allowed) && request.Email.Any(c => !allowed.Contains(c)))
            return AuthOperationResult.Fail("E-poçt ünvanında icazə verilməyən simvol var.");

        var policyErrors = await ValidatePasswordAsync(null, request.Password);
        if (policyErrors.Count > 0)
            return AuthOperationResult.Fail("Qeydiyyat alınmadı.", policyErrors);

        var pending = new PendingRegistration(
            request.FullName.Trim(),
            request.Email.Trim(),
            phone.Length > 0 ? ToInternationalPhone(phone) : null,
            request.GroupId,
            _userManager.PasswordHasher.HashPassword(new ApplicationUser(), request.Password),
            ip);

        await _outbox.EnqueueAsync(OutboxTypes.Registration, pending, "Registration", ct);
        return AuthOperationResult.Success();
    }

    public async Task CompleteRegistrationAsync(PendingRegistration registration, CancellationToken ct = default)
    {
        var existing = await _userManager.FindByEmailAsync(registration.Email);
        if (existing is not null)
        {
            await SendDuplicateRegistrationEmailAsync(existing, ct);
            return;
        }

        var groupExists = await _db.Groups.AnyAsync(g => g.Id == registration.GroupId, ct);
        var user = new ApplicationUser
        {
            UserName = registration.Email,
            Email = registration.Email,
            FullName = registration.FullName,
            PhoneNumber = registration.Phone,
            GroupId = groupExists ? registration.GroupId : null,
            PasswordHash = registration.PasswordHash,
            EmailConfirmed = false,
            CreatedAt = DateTime.UtcNow
        };

        // Şifrə sorğuda yoxlanılıb və heşlənib — burada parolsuz overload istifadə olunur.
        var created = await _userManager.CreateAsync(user);
        if (!created.Succeeded)
            throw new InvalidOperationException("Hesab yaradılmadı: " + string.Join("; ", created.Errors.Select(e => e.Code)));

        var role = await _userManager.AddToRoleAsync(user, Roles.Student);
        if (!role.Succeeded)
            throw new InvalidOperationException("Rol verilmədi: " + string.Join("; ", role.Errors.Select(e => e.Code)));

        _logger.LogInformation("Yeni tələbə qeydiyyatı: {UserId} (IP {Ip})", user.Id, registration.Ip);
        await SendConfirmationEmailAsync(user, ct);
    }

    private async Task<List<string>> ValidatePasswordAsync(ApplicationUser? user, string password)
    {
        var errors = new List<string>();
        foreach (var validator in _userManager.PasswordValidators)
        {
            var result = await validator.ValidateAsync(_userManager, user ?? new ApplicationUser(), password);
            errors.AddRange(result.Errors.Select(TranslateIdentityError));
        }
        return errors;
    }

    public async Task<AuthOperationResult> ConfirmEmailAsync(Guid userId, string token, CancellationToken ct = default)
    {
        var user = await _userManager.FindByIdAsync(userId.ToString());
        if (user is null || !TryDecodeToken(token, out var decoded))
            return AuthOperationResult.Fail(InvalidConfirmationLink);

        var result = await _userManager.ConfirmEmailAsync(user, decoded);
        return result.Succeeded
            ? AuthOperationResult.Success()
            : AuthOperationResult.Fail("Təsdiq linki etibarsızdır və ya vaxtı bitib.");
    }

    /// <summary>
    /// Bütün iş (axtarış, kodun yazılması, məktub) outbox-da görülür: sorğu hər e-poçt üçün eyni işi —
    /// bir yazını — edir, cavab müddətindən hesabın varlığını çıxarmaq olmur.
    /// </summary>
    public Task ForgotPasswordAsync(string email, CancellationToken ct = default) =>
        _outbox.EnqueueAsync(OutboxTypes.PasswordResetRequest, new PasswordResetRequestJob(email.Trim()), "PasswordResetRequest", ct);

    /// <summary>
    /// Kod bazada yalnız şifrələnmiş şəkildə (Data Protection) saxlanılır, istifadəçinin security stamp-ına
    /// bağlıdır və dəqiqədə ən çox bir dəfə yenilənir.
    /// </summary>
    public async Task IssuePasswordResetCodeAsync(string email, CancellationToken ct = default)
    {
        var user = await _userManager.FindByEmailAsync(email);
        if (user is null || string.IsNullOrEmpty(user.Email))
            return;

        var current = await ReadResetCodeAsync(user);
        if (current is not null && DateTimeOffset.UtcNow - current.IssuedAt < TimeSpan.FromSeconds(ResetCodeCooldownSeconds))
            return;

        var code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
        var state = new ResetCodeState(code, 0, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddMinutes(ResetCodeLifetimeMinutes));
        var written = await WriteResetCodeAsync(user, state);
        if (!written.Succeeded)
            throw new InvalidOperationException("Sıfırlama kodu yazılmadı: " + string.Join("; ", written.Errors.Select(e => e.Code)));

        await SendPasswordResetCodeEmailAsync(user, code, ct);
    }

    public async Task<AuthOperationResult> ResetPasswordAsync(ResetPasswordRequest request, string? ip, CancellationToken ct = default)
    {
        var user = await _userManager.FindByEmailAsync(request.Email);

        // Şifrə siyasəti koddan (və hesabın varlığından) əvvəl yoxlanılır: zəif şifrə yazanın cəhdi yanmasın,
        // cavab da mövcud və olmayan e-poçt üçün eyni olsun.
        var policyErrors = await ValidatePasswordAsync(user, request.NewPassword);
        if (policyErrors.Count > 0)
            return AuthOperationResult.Fail("Şifrə tələblərə uyğun deyil.", policyErrors);

        var state = user is null ? null : await ReadResetCodeAsync(user);
        if (user is null || state is null)
            return AuthOperationResult.Fail(InvalidResetCode);

        if (!CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(state.Code), Encoding.ASCII.GetBytes(request.Code)))
        {
            var attempts = state.Attempts + 1;

            // Paralel təxminlərdə sayğacın yazılması ConcurrencyStamp səbəbilə alınmır — o halda da kod ləğv edilir.
            var counted = attempts < ResetCodeMaxAttempts &&
                (await WriteResetCodeAsync(user, state with { Attempts = attempts })).Succeeded;
            if (!counted)
            {
                await DiscardResetCodeAsync(user.Id);
                _logger.LogWarning("Şifrə sıfırlama kodu səhv cəhdlərdən sonra ləğv edildi: {UserId} (IP {Ip})", user.Id, ip);
            }

            return AuthOperationResult.Fail(InvalidResetCode);
        }

        await _userManager.RemoveAuthenticationTokenAsync(user, ResetCodeProvider, ResetCodeName);

        // Kod e-poçta gəldiyi üçün poçt qutusuna sahiblik də sübut olunur.
        user.EmailConfirmed = true;

        var identityToken = await _userManager.GeneratePasswordResetTokenAsync(user);
        var result = await _userManager.ResetPasswordAsync(user, identityToken, request.NewPassword);
        if (!result.Succeeded)
            return AuthOperationResult.Fail("Şifrə sıfırlanmadı.", result.Errors.Select(TranslateIdentityError).ToList());

        await _userManager.ResetAccessFailedCountAsync(user);
        await _userManager.SetLockoutEndDateAsync(user, null);
        await _refreshTokens.RevokeAllForUserAsync(user.Id, ip, "Şifrə sıfırlandı.", ct);
        _logger.LogInformation("Şifrə sıfırlandı: {UserId} (IP {Ip})", user.Id, ip);

        await SendPasswordChangedEmailAsync(user, ct);
        return AuthOperationResult.Success();
    }

    private sealed record ResetCodeState(string Code, int Attempts, DateTimeOffset IssuedAt, DateTimeOffset ExpiresAt);

    private async Task<ResetCodeState?> ReadResetCodeAsync(ApplicationUser user)
    {
        var stored = await _userManager.GetAuthenticationTokenAsync(user, ResetCodeProvider, ResetCodeName);
        if (string.IsNullOrEmpty(stored))
            return null;

        try
        {
            // Vaxtı bitmiş kod burada CryptographicException atır.
            var parts = _resetCodes.Unprotect(stored, out var expiresAt).Split('|');
            if (parts.Length == 5 &&
                parts[0] == user.Id.ToString("N") &&
                parts[1] == (user.SecurityStamp ?? string.Empty) &&
                int.TryParse(parts[3], out var attempts) &&
                long.TryParse(parts[4], out var issuedAt))
            {
                return new ResetCodeState(parts[2], attempts, DateTimeOffset.FromUnixTimeSeconds(issuedAt), expiresAt);
            }
        }
        catch (CryptographicException)
        {
        }

        return null;
    }

    private Task<IdentityResult> WriteResetCodeAsync(ApplicationUser user, ResetCodeState state)
    {
        var payload = string.Join('|',
            user.Id.ToString("N"), user.SecurityStamp ?? string.Empty, state.Code, state.Attempts, state.IssuedAt.ToUnixTimeSeconds());
        return _userManager.SetAuthenticationTokenAsync(user, ResetCodeProvider, ResetCodeName, _resetCodes.Protect(payload, state.ExpiresAt));
    }

    private async Task DiscardResetCodeAsync(Guid userId)
    {
        // Uğursuz yazışdan sonra izlənən obyektlər köhnədir — istifadəçini bazadan təzədən oxuyuruq.
        _db.ChangeTracker.Clear();
        var fresh = await _userManager.FindByIdAsync(userId.ToString());
        if (fresh is not null)
            await _userManager.RemoveAuthenticationTokenAsync(fresh, ResetCodeProvider, ResetCodeName);
    }

    public async Task<AuthOperationResult> LoginAsync(LoginRequest request, string? ip, CancellationToken ct = default)
    {
        var user = await _userManager.FindByEmailAsync(request.Email);
        if (user is null)
        {
            // Mövcud hesabdakı şifrə yoxlaması qədər vaxt aparsın — cavab müddətindən e-poçtun varlığı bilinməsin.
            _userManager.PasswordHasher.HashPassword(new ApplicationUser(), request.Password);
            return AuthOperationResult.Fail(InvalidCredentials);
        }

        if (await _userManager.IsLockedOutAsync(user))
            return AuthOperationResult.Fail("Çox sayda uğursuz cəhd. 15 dəqiqədən sonra yenidən yoxlayın.");

        if (!await _userManager.CheckPasswordAsync(user, request.Password))
        {
            await _userManager.AccessFailedAsync(user);
            return AuthOperationResult.Fail(InvalidCredentials);
        }

        await _userManager.ResetAccessFailedCountAsync(user);

        // Şifrə yoxlamasından sonra: təsdiq vəziyyəti yalnız şifrəni bilənə açılır.
        if (!await _userManager.IsEmailConfirmedAsync(user))
        {
            await SendConfirmationEmailAsync(user, ct);
            return AuthOperationResult.Fail("E-poçt ünvanınız hələ təsdiqlənməyib. Poçtunuza yeni təsdiq linki göndərdik.");
        }

        return AuthOperationResult.Ok(await BuildResponseAsync(user, ip, ct));
    }

    public async Task<AuthOperationResult> RefreshAsync(string refreshToken, string? ip, CancellationToken ct = default)
    {
        var rotation = await _refreshTokens.RotateAsync(refreshToken, ip, ct);
        if (!rotation.Succeeded || rotation.User is null || rotation.RefreshToken is null)
            return AuthOperationResult.Fail(rotation.Error ?? "Sessiya bitib.");

        var roles = await _userManager.GetRolesAsync(rotation.User);
        var (access, expires) = _tokens.CreateAccessToken(rotation.User, roles);

        return AuthOperationResult.Ok(new AuthResponse
        {
            AccessToken = access,
            AccessTokenExpiresAt = expires,
            RefreshToken = rotation.RefreshToken,
            User = await ToDtoAsync(rotation.User, roles, ct)
        });
    }

    public Task LogoutAsync(string refreshToken, string? ip, CancellationToken ct = default) =>
        _refreshTokens.RevokeAsync(refreshToken, ip, ct);

    public async Task<UserDto?> GetMeAsync(Guid userId, CancellationToken ct = default)
    {
        var user = await _userManager.FindByIdAsync(userId.ToString());
        if (user is null)
            return null;

        return await ToDtoAsync(user, await _userManager.GetRolesAsync(user), ct);
    }

    private async Task SendConfirmationEmailAsync(ApplicationUser user, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(user.Email))
            return;

        var token = await _userManager.GenerateEmailConfirmationTokenAsync(user);
        var link = $"{_webBaseUrl}/confirm-email?userId={user.Id}&token={EncodeToken(token)}";

        var body = EmailTemplate.Build(
            _webBaseUrl,
            "E-poçt ünvanınızı təsdiqləyin",
            new[]
            {
                $"Salam, <strong>{EmailTemplate.Encode(user.FullName)}</strong>!",
                "AZMİU Tələbə Portalında hesab yaratdığınız üçün təşəkkür edirik. Hesabınızı aktivləşdirmək üçün e-poçt ünvanınızı təsdiqləməlisiniz.",
                "Təsdiqdən sonra daxil olub qrupunuzun dərs cədvəlinə və elanlara baxa bilərsiniz."
            },
            buttonText: "E-poçt ünvanımı təsdiqlə",
            buttonUrl: link,
            footerNote: "Təsdiq linki 24 saat ərzində etibarlıdır.");

        await _outbox.EnqueueEmailAsync(new EmailMessage(user.Email, "AZMİU — e-poçt ünvanınızı təsdiqləyin", body, "EmailConfirmation"), ct);
    }

    private Task SendDuplicateRegistrationEmailAsync(ApplicationUser user, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(user.Email))
            return Task.CompletedTask;

        var body = EmailTemplate.Build(
            _webBaseUrl,
            "Bu e-poçt ilə qeydiyyat cəhdi oldu",
            new[]
            {
                $"Salam, <strong>{EmailTemplate.Encode(user.FullName)}</strong>!",
                "Kimsə sizin e-poçt ünvanınızla AZMİU Tələbə Portalında yeni hesab yaratmağa çalışdı. Bu ünvanla hesabınız artıq mövcud olduğu üçün yeni hesab yaradılmadı.",
                "<strong>Bu siz idinizsə:</strong> mövcud hesabınıza daxil olun. Şifrənizi xatırlamırsınızsa, aşağıdakı düymə ilə bərpa edə bilərsiniz.",
                "<strong>Bu siz deyildinizsə:</strong> heç bir addım atmağa ehtiyac yoxdur — hesabınız təhlükəsizdir və heç nə dəyişməyib."
            },
            buttonText: "Şifrəni bərpa et",
            buttonUrl: $"{_webBaseUrl}/forgot-password",
            footerNote: "Təhlükəsizlik üçün şifrənizi heç kimlə paylaşmayın.");

        return _outbox.EnqueueEmailAsync(new EmailMessage(user.Email, "AZMİU — hesabınızla bağlı bildiriş", body, "DuplicateRegistration"), ct);
    }

    private Task SendPasswordResetCodeEmailAsync(ApplicationUser user, string code, CancellationToken ct)
    {
        var link = $"{_webBaseUrl}/reset-password?email={Uri.EscapeDataString(user.Email!)}";
        var body = EmailTemplate.Build(
            _webBaseUrl,
            "Şifrə sıfırlama kodu",
            new[]
            {
                $"Salam, <strong>{EmailTemplate.Encode(user.FullName)}</strong>!",
                "Hesabınız üçün şifrə sıfırlama tələb olundu. Kodunuz:",
                $"<strong style=\"font-size:26px;letter-spacing:6px;\">{code}</strong>",
                $"Kod {ResetCodeLifetimeMinutes} dəqiqə ərzində etibarlıdır. Onu sıfırlama səhifəsində daxil edin və heç kimlə paylaşmayın — universitet əməkdaşları bu kodu heç vaxt soruşmur."
            },
            buttonText: "Sıfırlama səhifəsini aç",
            buttonUrl: link,
            footerNote: "Bu sorğunu siz etməmisinizsə, məktubu nəzərə almayın — şifrəniz dəyişməyəcək.");

        return _outbox.EnqueueEmailAsync(new EmailMessage(user.Email!, "AZMİU — şifrə sıfırlama kodu", body, "PasswordReset"), ct);
    }

    private Task SendPasswordChangedEmailAsync(ApplicationUser user, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(user.Email))
            return Task.CompletedTask;

        var body = EmailTemplate.Build(
            _webBaseUrl,
            "Şifrəniz dəyişdirildi",
            new[]
            {
                $"Salam, <strong>{EmailTemplate.Encode(user.FullName)}</strong>!",
                $"Hesabınızın şifrəsi {AzClock.Now:dd.MM.yyyy HH:mm} (Bakı vaxtı) sıfırlama kodu ilə yeniləndi. Bütün cihazlardakı sessiyalar bağlandı.",
                "<strong>Bu siz deyildinizsə:</strong> dərhal şifrənizi yenidən sıfırlayın və universitetin tədris şöbəsinə məlumat verin."
            },
            buttonText: "Şifrəni yenidən sıfırla",
            buttonUrl: $"{_webBaseUrl}/forgot-password",
            footerNote: "Təhlükəsizlik üçün şifrənizi heç kimlə paylaşmayın.");

        return _outbox.EnqueueEmailAsync(new EmailMessage(user.Email, "AZMİU — şifrəniz dəyişdirildi", body, "PasswordChanged"), ct);
    }

    private static string EncodeToken(string token) =>
        WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));

    private static bool TryDecodeToken(string encoded, out string decoded)
    {
        try
        {
            decoded = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(encoded));
            return true;
        }
        catch (FormatException)
        {
            decoded = string.Empty;
            return false;
        }
    }

    /// <summary>"0501234567" → "+994501234567": nömrə bazada vahid formatda saxlanılır.</summary>
    private static string ToInternationalPhone(string normalized) =>
        normalized.StartsWith('0') ? "+994" + normalized[1..] : normalized;

    private async Task<AuthResponse> BuildResponseAsync(ApplicationUser user, string? ip, CancellationToken ct)
    {
        var roles = await _userManager.GetRolesAsync(user);
        var (access, expires) = _tokens.CreateAccessToken(user, roles);
        var refresh = await _refreshTokens.CreateAsync(user, ip, ct);

        return new AuthResponse
        {
            AccessToken = access,
            AccessTokenExpiresAt = expires,
            RefreshToken = refresh,
            User = await ToDtoAsync(user, roles, ct)
        };
    }

    private async Task<UserDto> ToDtoAsync(ApplicationUser user, IEnumerable<string> roles, CancellationToken ct)
    {
        var groupCode = user.GroupId is { } groupId
            ? await _db.Groups.Where(g => g.Id == groupId).Select(g => g.Code).FirstOrDefaultAsync(ct)
            : null;

        return new UserDto
        {
            Id = user.Id,
            Email = user.Email ?? string.Empty,
            FullName = user.FullName,
            GroupId = user.GroupId,
            GroupCode = groupCode,
            Roles = roles.ToList()
        };
    }

    private static string TranslateIdentityError(IdentityError error) => error.Code switch
    {
        nameof(IdentityErrorDescriber.PasswordTooShort) => "Şifrə ən azı 8 simvol olmalıdır.",
        nameof(IdentityErrorDescriber.PasswordRequiresDigit) => "Şifrədə ən azı bir rəqəm olmalıdır.",
        nameof(IdentityErrorDescriber.PasswordRequiresUpper) => "Şifrədə ən azı bir böyük hərf olmalıdır.",
        nameof(IdentityErrorDescriber.PasswordRequiresLower) => "Şifrədə ən azı bir kiçik hərf olmalıdır.",
        nameof(IdentityErrorDescriber.DuplicateEmail) or nameof(IdentityErrorDescriber.DuplicateUserName) => "Bu e-poçt ilə artıq hesab var.",
        nameof(IdentityErrorDescriber.InvalidEmail) => "E-poçt ünvanı düzgün deyil.",
        _ => error.Description
    };
}
