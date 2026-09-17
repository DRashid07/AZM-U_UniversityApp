using System.ComponentModel.DataAnnotations;

namespace Azmiu.Api.Entities;

/// <summary>
/// İdarəetmə əməliyyatlarının dəyişilməz izi: kim, nə vaxt, hansı resursla nə etdi.
/// Yalnız admin panelindən oxunur — silinmə/redaktə endpoint-i qəsdən yoxdur.
/// </summary>
public class AuditLog
{
    public int Id { get; set; }

    public Guid? ActorId { get; set; }

    [MaxLength(150)]
    public string ActorName { get; set; } = string.Empty;

    [MaxLength(30)]
    public string? ActorRole { get; set; }

    [MaxLength(64)]
    public string? IpAddress { get; set; }

    [Required]
    [MaxLength(100)]
    public string Action { get; set; } = string.Empty;

    [MaxLength(60)]
    public string? EntityType { get; set; }

    [MaxLength(60)]
    public string? EntityId { get; set; }

    [MaxLength(500)]
    public string? Details { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
