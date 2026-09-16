using System.ComponentModel.DataAnnotations;
using Azmiu.Shared.Enums;

namespace Azmiu.Shared.Dtos.Announcements;

public class AnnouncementDto
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public AnnouncementSource Source { get; set; }
    public AnnouncementCategory Category { get; set; }
    public string? ContactInfo { get; set; }
    public int? FacultyId { get; set; }
    public string? FacultyName { get; set; }
    public bool IsPinned { get; set; }
    public Guid AuthorId { get; set; }
    public string AuthorName { get; set; } = string.Empty;
    public string? AuthorGroup { get; set; }
    public DateTime CreatedAt { get; set; }
    public bool CanDelete { get; set; }
}

public class AnnouncementListRequest
{
    public AnnouncementSource? Source { get; set; }
    public AnnouncementCategory? Category { get; set; }
    public string? Search { get; set; }
    public bool Mine { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
}

public class AnnouncementOverviewDto
{
    public int University { get; set; }
    public int Student { get; set; }
    public int Mine { get; set; }
}

public class CreateAnnouncementRequest
{
    [Required(ErrorMessage = "Başlıq vacibdir.")]
    [StringLength(150, MinimumLength = 5, ErrorMessage = "Başlıq 5–150 simvol olmalıdır.")]
    public string Title { get; set; } = string.Empty;

    [Required(ErrorMessage = "Mətn vacibdir.")]
    [StringLength(4000, MinimumLength = 10, ErrorMessage = "Mətn 10–4000 simvol olmalıdır.")]
    public string Body { get; set; } = string.Empty;

    public AnnouncementCategory Category { get; set; } = AnnouncementCategory.Other;

    [StringLength(120, ErrorMessage = "Əlaqə məlumatı ən çox 120 simvol ola bilər.")]
    public string? ContactInfo { get; set; }

    /// <summary>Yalnız admin üçün nəzərə alınır — rəsmi universitet elanı.</summary>
    public bool Official { get; set; }

    /// <summary>Rəsmi elanın hədəf fakültəsi; boşdursa bütün tələbələr üçündür.</summary>
    public int? FacultyId { get; set; }
}
