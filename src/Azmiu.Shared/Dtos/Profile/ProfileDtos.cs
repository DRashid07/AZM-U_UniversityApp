using System.ComponentModel.DataAnnotations;
using Azmiu.Shared.Dtos.Auth;
using Azmiu.Shared.Enums;

namespace Azmiu.Shared.Dtos.Profile;

public class ProfileDto
{
    public Guid Id { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;

    /// <summary>+994XXXXXXXXX formatında (qeydiyyatdakı kimi).</summary>
    public string? Phone { get; set; }

    public List<string> Roles { get; set; } = new();
    public int? GroupId { get; set; }
    public string? GroupCode { get; set; }
    public int? GroupCourse { get; set; }
    public string? FacultyName { get; set; }
    public AccountApproval Approval { get; set; }

    /// <summary>Bildiriş məktubları (tapşırıq, qiymət, elan). Təhlükəsizlik məktubları həmişə gedir.</summary>
    public bool EmailNotifications { get; set; }

    public DateTime CreatedAt { get; set; }

    /// <summary>Gözləyən qrup dəyişmə sorğusu (varsa).</summary>
    public GroupChangeRequestDto? PendingGroupRequest { get; set; }
}

public class UpdateProfileRequest : IValidatableObject
{
    [Required(ErrorMessage = "Ad və soyad vacibdir.")]
    [StringLength(100, MinimumLength = 3, ErrorMessage = "Ad 3–100 simvol olmalıdır.")]
    public string FullName { get; set; } = string.Empty;

    public string? Phone { get; set; }

    public bool EmailNotifications { get; set; } = true;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        var phone = RegisterRequest.NormalizePhone(Phone);
        if (phone.Length > 0 && !RegisterRequest.IsValidAzPhone(phone))
            yield return new ValidationResult(RegisterRequest.PhoneFormatError, new[] { nameof(Phone) });
    }
}

public class ChangePasswordRequest
{
    [Required(ErrorMessage = "Cari şifrə vacibdir.")]
    public string CurrentPassword { get; set; } = string.Empty;

    [Required(ErrorMessage = "Yeni şifrə vacibdir.")]
    [StringLength(100, MinimumLength = 8, ErrorMessage = "Şifrə ən azı 8 simvol olmalıdır.")]
    public string NewPassword { get; set; } = string.Empty;

    [Compare(nameof(NewPassword), ErrorMessage = "Şifrələr uyğun gəlmir.")]
    public string ConfirmPassword { get; set; } = string.Empty;
}

public class ChangeEmailRequest
{
    [Required(ErrorMessage = "Yeni e-poçt vacibdir.")]
    [EmailAddress(ErrorMessage = "Düzgün e-poçt daxil edin.")]
    [StringLength(254)]
    public string NewEmail { get; set; } = string.Empty;

    [Required(ErrorMessage = "Təsdiq üçün şifrənizi yazın.")]
    public string Password { get; set; } = string.Empty;
}

/// <summary>Yeni ünvana gedən linkdən gəlir — link başqa brauzerdə də açıla bilər, ona görə giriş tələb olunmur.</summary>
public class ConfirmEmailChangeRequest
{
    public Guid UserId { get; set; }

    [Required]
    public string Email { get; set; } = string.Empty;

    [Required]
    public string Token { get; set; } = string.Empty;
}

public class DeleteAccountRequest
{
    /// <summary>Hesabı silmək üçün yazılmalı olan söz — təsadüfi kliklə silinməsin.</summary>
    public const string ConfirmationWord = "SİL";

    [Required(ErrorMessage = "Şifrənizi yazın.")]
    public string Password { get; set; } = string.Empty;

    [Required(ErrorMessage = "Təsdiq üçün SİL yazın.")]
    public string Confirmation { get; set; } = string.Empty;
}

public class CreateGroupChangeRequest
{
    [Range(1, int.MaxValue, ErrorMessage = "Yeni qrupu seç.")]
    public int GroupId { get; set; }

    [StringLength(300, ErrorMessage = "Səbəb ən çox 300 simvol ola bilər.")]
    public string? Reason { get; set; }
}

public class GroupChangeRequestDto
{
    public int Id { get; set; }
    public Guid UserId { get; set; }
    public string StudentName { get; set; } = string.Empty;
    public string StudentEmail { get; set; } = string.Empty;
    public string? FromGroupCode { get; set; }
    public int ToGroupId { get; set; }
    public string ToGroupCode { get; set; } = string.Empty;
    public string? Reason { get; set; }
    public RequestStatus Status { get; set; }
    public string? AdminNote { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ResolvedAt { get; set; }
}
