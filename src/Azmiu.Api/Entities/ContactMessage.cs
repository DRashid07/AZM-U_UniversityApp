using System.ComponentModel.DataAnnotations;
using Azmiu.Shared.Enums;

namespace Azmiu.Api.Entities;

/// <summary>/contact formasından gələn müraciət: portalla bağlı problem, cədvəldəki səhv, təklif.</summary>
public class ContactMessage
{
    public int Id { get; set; }

    [Required]
    [MaxLength(100)]
    public string Name { get; set; } = string.Empty;

    [Required]
    [MaxLength(254)]
    public string Email { get; set; } = string.Empty;

    public ContactTopic Topic { get; set; }

    [Required]
    [MaxLength(150)]
    public string Subject { get; set; } = string.Empty;

    [Required]
    [MaxLength(2000)]
    public string Body { get; set; } = string.Empty;

    /// <summary>Daxil olmuş istifadəçinin hesabı (anonim müraciətdə boşdur). Hesab silinəndə boşalır.</summary>
    public Guid? UserId { get; set; }
    public ApplicationUser? User { get; set; }

    public ContactStatus Status { get; set; } = ContactStatus.New;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? HandledAt { get; set; }
}
