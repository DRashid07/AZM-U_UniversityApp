using System.ComponentModel.DataAnnotations;

namespace Azmiu.Api.Entities;

/// <summary>Saytdaxili bildiriş (başlıqdakı zəng). Məktub ayrıca, outbox ilə gedir.</summary>
public class Notification
{
    public int Id { get; set; }

    public Guid UserId { get; set; }
    public ApplicationUser? User { get; set; }

    [MaxLength(30)]
    public string Type { get; set; } = string.Empty;

    [MaxLength(200)]
    public string Title { get; set; } = string.Empty;

    [MaxLength(1000)]
    public string Message { get; set; } = string.Empty;

    /// <summary>Portal daxilində yol, məs. <c>/cloud</c>.</summary>
    [MaxLength(300)]
    public string? Link { get; set; }

    public bool IsRead { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
