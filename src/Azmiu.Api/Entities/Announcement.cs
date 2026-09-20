using System.ComponentModel.DataAnnotations;
using Azmiu.Shared.Enums;

namespace Azmiu.Api.Entities;

public class Announcement
{
    public int Id { get; set; }

    /// <summary>Kanonik ünvanın oxunaqlı hissəsi (V7 kimi): bir dəfə verilir, başlıq redaktə olunanda dəyişmir.</summary>
    [MaxLength(100)]
    public string? Slug { get; set; }

    [Required]
    [MaxLength(150)]
    public string Title { get; set; } = string.Empty;

    [Required]
    [MaxLength(4000)]
    public string Body { get; set; } = string.Empty;

    public AnnouncementSource Source { get; set; }
    public AnnouncementCategory Category { get; set; }

    [MaxLength(120)]
    public string? ContactInfo { get; set; }

    public int? FacultyId { get; set; }
    public Faculty? Faculty { get; set; }

    public bool IsPinned { get; set; }

    public Guid AuthorId { get; set; }
    public ApplicationUser? Author { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>Dərcdən sonrakı son redaktə — elanda «redaktə olunub» kimi göstərilir.</summary>
    public DateTime? UpdatedAt { get; set; }

    /// <summary>
    /// Elanın göstərilmə müddətinin sonu (UTC, son günün Bakı vaxtı ilə gecəyarısı). Bundan sonra elan lentlərdən
    /// çıxır, yalnız müəllif və admin görür. null — müddətsiz (rəsmi və müəllim elanlarında standartdır).
    /// </summary>
    public DateTime? ExpiresAt { get; set; }

    /// <summary>Anbardakı şəkil (təsadüfi adla, metaməlumatı silinmiş); şəkil yoxdursa null.</summary>
    [MaxLength(200)]
    public string? ImagePath { get; set; }

    [MaxLength(40)]
    public string? ImageContentType { get; set; }
}
