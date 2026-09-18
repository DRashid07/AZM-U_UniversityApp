using System.ComponentModel.DataAnnotations;
using Azmiu.Shared.Enums;

namespace Azmiu.Api.Entities;

/// <summary>
/// İstifadəçinin elan barədə şikayəti. Elan silinsə də şikayət qalır (AnnouncementId boşalır, başlıq saxlanılır):
/// admin qərarının izi və şikayətçiyə cavab itmir. Bir istifadəçi eyni elanı bir dəfə şikayət edir.
/// </summary>
public class AnnouncementReport
{
    public int Id { get; set; }

    public int? AnnouncementId { get; set; }
    public Announcement? Announcement { get; set; }

    [MaxLength(150)]
    public string AnnouncementTitle { get; set; } = string.Empty;

    public Guid ReporterId { get; set; }
    public ApplicationUser? Reporter { get; set; }

    public ReportReason Reason { get; set; }

    [MaxLength(500)]
    public string? Comment { get; set; }

    public ReportStatus Status { get; set; }

    [MaxLength(500)]
    public string? AdminNote { get; set; }

    public Guid? ResolvedById { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? ResolvedAt { get; set; }
}
