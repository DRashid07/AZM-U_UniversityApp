using System.ComponentModel.DataAnnotations;
using Azmiu.Shared.Enums;

namespace Azmiu.Shared.Dtos.Announcements;

public class CreateReportRequest
{
    public ReportReason Reason { get; set; } = ReportReason.Spam;

    [StringLength(500, ErrorMessage = "Şərh ən çox 500 simvol ola bilər.")]
    public string? Comment { get; set; }
}

public class ReportDto
{
    public int Id { get; set; }

    /// <summary>Elan silinibsə null — şikayətin tarixçəsi qalır.</summary>
    public int? AnnouncementId { get; set; }

    public string AnnouncementTitle { get; set; } = string.Empty;
    public string? AnnouncementAuthor { get; set; }
    public string ReporterName { get; set; } = string.Empty;
    public ReportReason Reason { get; set; }
    public string? Comment { get; set; }
    public ReportStatus Status { get; set; }
    public string? AdminNote { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ResolvedAt { get; set; }

    /// <summary>Eyni elana açıq şikayətlərin sayı — admin bir neçə şikayəti bir qərarla bağlayır.</summary>
    public int OpenReportsForAnnouncement { get; set; }
}

public class ResolveReportRequest
{
    /// <summary>true — elan silinir; false — elan qalır, şikayət qəbul edilmiş sayılır (məs. müəllif düzəldib).</summary>
    public bool DeleteAnnouncement { get; set; }

    [StringLength(500, ErrorMessage = "Qeyd ən çox 500 simvol ola bilər.")]
    public string? Note { get; set; }
}
