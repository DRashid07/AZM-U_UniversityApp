using System.ComponentModel.DataAnnotations;
using Azmiu.Shared.Enums;

namespace Azmiu.Shared.Dtos.Admin;

public class AdminUserDto
{
    public Guid Id { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public List<string> Roles { get; set; } = new();
    public int? GroupId { get; set; }
    public string? GroupCode { get; set; }
    public AccountApproval Approval { get; set; }
    public bool EmailConfirmed { get; set; }
    public bool IsBlocked { get; set; }
    public string? BlockReason { get; set; }
    public DateTime CreatedAt { get; set; }
}

public enum AdminUserFilter
{
    All = 0,
    Pending = 1,
    Blocked = 2
}

public class AdminUserQuery
{
    /// <summary>Ad və ya e-poçtda axtarış.</summary>
    public string? Search { get; set; }

    /// <summary>Student / Teacher / Admin.</summary>
    public string? Role { get; set; }

    public int? GroupId { get; set; }
    public AdminUserFilter Filter { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
}

/// <summary>Admin panelinin nişanları: nə qədər iş gözləyir.</summary>
public class AdminOverviewDto
{
    public int PendingUsers { get; set; }
    public int PendingGroupRequests { get; set; }
    public int OpenReports { get; set; }

    /// <summary>Əlaqə formasından gəlib hələ baxılmamış müraciətlər.</summary>
    public int NewContactMessages { get; set; }
}

public class ApproveUsersRequest
{
    [MinLength(1, ErrorMessage = "Heç bir hesab seçilməyib.")]
    public List<Guid> UserIds { get; set; } = new();
}

public class BlockUserRequest
{
    [Required(ErrorMessage = "Bloklama səbəbini yazın.")]
    [StringLength(300, MinimumLength = 3, ErrorMessage = "Səbəb 3–300 simvol olmalıdır.")]
    public string Reason { get; set; } = string.Empty;
}

public class SetUserGroupRequest
{
    /// <summary>null — qrupdan çıxarmaq.</summary>
    public int? GroupId { get; set; }
}

/// <summary>Admin qərarına qısa qeyd (rədd səbəbi, şikayətə cavab).</summary>
public class AdminNoteRequest
{
    [StringLength(500, ErrorMessage = "Qeyd ən çox 500 simvol ola bilər.")]
    public string? Note { get; set; }
}
