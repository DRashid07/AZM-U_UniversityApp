using System.ComponentModel.DataAnnotations;
using Azmiu.Shared.Enums;
using Microsoft.AspNetCore.Identity;

namespace Azmiu.Api.Entities;

public class ApplicationUser : IdentityUser<Guid>
{
    [MaxLength(100)]
    public string FullName { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public int? GroupId { get; set; }
    public StudyGroup? Group { get; set; }

    /// <summary>
    /// Universitet domenindən qeydiyyat dərhal təsdiqlənir; başqa e-poçtla qeydiyyat admin təsdiq edənə qədər
    /// buluda və elan yazmağa çıxış vermir. Köhnə hesablar və admin yaratdığı müəllimlər təsdiqlidir.
    /// </summary>
    public AccountApproval Approval { get; set; } = AccountApproval.Approved;

    public DateTime? ApprovedAt { get; set; }

    /// <summary>
    /// Admin bloku. Kilid (lockout) ilə qarışdırılmır: şifrə sıfırlaması kilidi açır, bloku isə açmır.
    /// </summary>
    public bool IsBlocked { get; set; }

    [MaxLength(300)]
    public string? BlockReason { get; set; }

    public DateTime? BlockedAt { get; set; }

    /// <summary>Tapşırıq, qiymət, elan məktubları. Təhlükəsizlik məktubları (şifrə, e-poçt, blok) həmişə gedir.</summary>
    public bool EmailNotifications { get; set; } = true;

    public ICollection<RefreshToken> RefreshTokens { get; set; } = new List<RefreshToken>();
}
