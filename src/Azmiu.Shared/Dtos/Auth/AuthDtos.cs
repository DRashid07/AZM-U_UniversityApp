using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;
using Azmiu.Shared.Enums;

namespace Azmiu.Shared.Dtos.Auth;

public class LoginRequest
{
    [Required(ErrorMessage = "E-poçt vacibdir.")]
    [EmailAddress(ErrorMessage = "Düzgün e-poçt daxil edin.")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Şifrə vacibdir.")]
    public string Password { get; set; } = string.Empty;
}

public class RegisterRequest : IValidatableObject
{
    public const string PhoneFormatError =
        "Telefon +994 və ya 0 ilə başlayan Azərbaycan nömrəsi olmalıdır (50, 51, 55, 60, 70, 77, 99).";

    [Required(ErrorMessage = "Ad və soyad vacibdir.")]
    [StringLength(100, MinimumLength = 3, ErrorMessage = "Ad ən azı 3 simvol olmalıdır.")]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "E-poçt vacibdir.")]
    [EmailAddress(ErrorMessage = "Düzgün e-poçt daxil edin.")]
    [StringLength(254, ErrorMessage = "E-poçt çox uzundur.")]
    public string Email { get; set; } = string.Empty;

    [StringLength(20, ErrorMessage = "Telefon nömrəsi çox uzundur.")]
    public string? Phone { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Qrupunuzu seçin.")]
    public int GroupId { get; set; }

    [Required(ErrorMessage = "Şifrə vacibdir.")]
    [StringLength(100, MinimumLength = 8, ErrorMessage = "Şifrə ən azı 8 simvol olmalıdır.")]
    public string Password { get; set; } = string.Empty;

    [Compare(nameof(Password), ErrorMessage = "Şifrələr uyğun gəlmir.")]
    public string ConfirmPassword { get; set; } = string.Empty;

    /// <summary>Honeypot — insanlar bu sahəni görmür, dolu gələrsə bot sayılır.</summary>
    public string? Website { get; set; }

    /// <summary>Formun açıldığı an (unix ms) — çox sürətli göndərilən formlar bot sayılır.</summary>
    public long? FormLoadedAt { get; set; }

    public static string NormalizePhone(string? phone) =>
        Regex.Replace(phone ?? string.Empty, @"[\s\-()]", string.Empty);

    /// <summary>Bazada nömrə həmişə +994XXXXXXXXX kimi saxlanılır.</summary>
    public static string ToInternationalPhone(string normalized) =>
        normalized.StartsWith('0') ? "+994" + normalized[1..] : normalized;

    public static bool IsValidAzPhone(string normalized) =>
        Regex.IsMatch(normalized, @"^(\+994|0)(50|51|55|60|70|77|99)\d{7}$");

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        var normalized = NormalizePhone(Phone);
        if (normalized.Length > 0 && !IsValidAzPhone(normalized))
            yield return new ValidationResult(PhoneFormatError, new[] { nameof(Phone) });
    }
}

public class ConfirmEmailRequest
{
    [Required]
    public Guid UserId { get; set; }

    [Required]
    [StringLength(2048)]
    public string Token { get; set; } = string.Empty;
}

public class ForgotPasswordRequest
{
    [Required(ErrorMessage = "E-poçt vacibdir.")]
    [EmailAddress(ErrorMessage = "Düzgün e-poçt daxil edin.")]
    [StringLength(254, ErrorMessage = "E-poçt çox uzundur.")]
    public string Email { get; set; } = string.Empty;
}

public class ResetPasswordRequest
{
    [Required(ErrorMessage = "E-poçt vacibdir.")]
    [EmailAddress(ErrorMessage = "Düzgün e-poçt daxil edin.")]
    [StringLength(254, ErrorMessage = "E-poçt çox uzundur.")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Sıfırlama kodu vacibdir.")]
    [RegularExpression(@"^\d{6}$", ErrorMessage = "6 rəqəmli kodu daxil edin.")]
    public string Code { get; set; } = string.Empty;

    [Required(ErrorMessage = "Yeni şifrə vacibdir.")]
    [StringLength(100, MinimumLength = 8, ErrorMessage = "Şifrə ən azı 8 simvol olmalıdır.")]
    public string NewPassword { get; set; } = string.Empty;

    [Compare(nameof(NewPassword), ErrorMessage = "Şifrələr uyğun gəlmir.")]
    public string ConfirmPassword { get; set; } = string.Empty;
}

public class RefreshRequest
{
    [Required]
    public string RefreshToken { get; set; } = string.Empty;
}

public class AuthResponse
{
    public string AccessToken { get; set; } = string.Empty;
    public string RefreshToken { get; set; } = string.Empty;
    public DateTime AccessTokenExpiresAt { get; set; }
    public UserDto User { get; set; } = new();

    /// <summary>Şifrə düzdür, amma hesabda 2FA açıqdır: tokenlər yoxdur, yalnız 5 dəqiqəlik ara token var.</summary>
    public bool RequiresTwoFactor { get; set; }
    public string TwoFactorToken { get; set; } = string.Empty;
}

public class LoginTwoFactorRequest
{
    [Required]
    [StringLength(4096)]
    public string TwoFactorToken { get; set; } = string.Empty;

    [Required(ErrorMessage = "Kod vacibdir.")]
    [StringLength(32, ErrorMessage = "Kod çox uzundur.")]
    public string Code { get; set; } = string.Empty;
}

/// <summary>2FA-nı aktivləşdirmək, söndürmək və ehtiyat kodları yeniləmək üçün autentifikator kodu.</summary>
public class TwoFactorCodeRequest
{
    [Required(ErrorMessage = "Kod vacibdir.")]
    [StringLength(32, ErrorMessage = "Kod çox uzundur.")]
    public string Code { get; set; } = string.Empty;
}

public class TwoFactorSetupResponse
{
    /// <summary>Əl ilə daxil etmək üçün 4-4 qruplanmış açar.</summary>
    public string SharedKey { get; set; } = string.Empty;
    public string AuthenticatorUri { get; set; } = string.Empty;
}

public class TwoFactorStatusResponse
{
    public bool Enabled { get; set; }
    public int RecoveryCodesLeft { get; set; }
}

public class RecoveryCodesResponse
{
    public List<string> Codes { get; set; } = new();
}

public class UserDto
{
    public Guid Id { get; set; }
    public string Email { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public int? GroupId { get; set; }
    public string? GroupCode { get; set; }
    public List<string> Roles { get; set; } = new();

    /// <summary>Təsdiq gözləyən hesab buluda və elan yazmağa çıxış almır.</summary>
    public AccountApproval Approval { get; set; }
}

/// <summary>Qrupsuz qalmış tələbənin (məs. qrupu silinib) özünə qrup seçməsi.</summary>
public class ChooseGroupRequest
{
    [Range(1, int.MaxValue, ErrorMessage = "Qrupunu seç.")]
    public int GroupId { get; set; }
}
