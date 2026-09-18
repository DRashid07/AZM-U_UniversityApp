using System.ComponentModel.DataAnnotations;
using Azmiu.Shared.Enums;

namespace Azmiu.Api.Entities;

/// <summary>
/// Tələbənin başqa qrupa keçmə sorğusu. Admin təsdiq edəndə keçir — tələbə öz başına başqa qrupun buludunu
/// görə bilməsin. Bir tələbənin eyni anda bir gözləyən sorğusu olur.
/// </summary>
public class GroupChangeRequest
{
    public int Id { get; set; }

    public Guid UserId { get; set; }
    public ApplicationUser? User { get; set; }

    /// <summary>Sorğu anındakı qrup (qrup sonradan silinsə də kod qalsın deyə mətn kimi).</summary>
    [MaxLength(30)]
    public string? FromGroupCode { get; set; }

    public int ToGroupId { get; set; }
    public StudyGroup? ToGroup { get; set; }

    [MaxLength(300)]
    public string? Reason { get; set; }

    public RequestStatus Status { get; set; }

    [MaxLength(500)]
    public string? AdminNote { get; set; }

    public Guid? ResolvedById { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? ResolvedAt { get; set; }
}
