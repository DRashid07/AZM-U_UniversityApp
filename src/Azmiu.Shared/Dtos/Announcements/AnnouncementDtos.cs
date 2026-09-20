using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using Azmiu.Shared.Academic;
using Azmiu.Shared.Enums;

namespace Azmiu.Shared.Dtos.Announcements;

public class AnnouncementDto
{
    public int Id { get; set; }

    /// <summary>Ünvanda görünən oxunaqlı hissə (/announcements/payiz-semestri…). Başlıq dəyişəndə sabit qalır.</summary>
    public string? Slug { get; set; }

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

    /// <summary>Elan dərcdən sonra redaktə olunubsa, son dəyişikliyin vaxtı.</summary>
    public DateTime? UpdatedAt { get; set; }

    /// <summary>Müəllif və admin redaktə edib silə bilir.</summary>
    public bool CanDelete { get; set; }

    public bool CanEdit => CanDelete;

    /// <summary>Göstərilmə müddətinin sonu (UTC); null — müddətsiz.</summary>
    public DateTime? ExpiresAt { get; set; }

    /// <summary>Müddəti bitib: lentlərdə görünmür, yalnız müəllif və admin açır.</summary>
    public bool IsExpired { get; set; }

    /// <summary>Şəklin versiyası (hər yükləmədə dəyişir); şəkil yoxdursa null.</summary>
    public string? ImageVersion { get; set; }

    /// <summary>Elanın göstərildiyi son gün (Bakı vaxtı ilə).</summary>
    [JsonIgnore]
    public DateOnly? LastDay => ExpiresAt is { } at ? DateOnly.FromDateTime(at.ToAz().AddTicks(-1)) : null;

    /// <summary>Web-in şəkil ünvanı — versiya ilə, ona görə brauzer yeni şəkli köhnə keşdən göstərmir.</summary>
    [JsonIgnore]
    public string? ImageUrl => ImageVersion is null ? null : $"/media/announcements/{Id}?v={ImageVersion}";
}

/// <summary>Elanın müddəti və şəkli üçün hədlər — form da, API da bunları işlədir.</summary>
public static class AnnouncementRules
{
    /// <summary>Tələbə elanı standart olaraq 30 gün göstərilir, ən çox 60 gün.</summary>
    public const int StudentDefaultDays = 30;
    public const int StudentMaxDays = 60;

    /// <summary>Rəsmi və müəllim elanı müddətsiz ola bilər; müddət qoyulubsa ən çox bir il.</summary>
    public const int StaffMaxDays = 365;

    /// <summary>Müddəti bitmiş tələbə elanı bu qədər gün sonra (şəkli ilə birlikdə) tamamilə silinir.</summary>
    public const int PurgeAfterDays = 30;

    public const long ImageMaxBytes = 5L * 1024 * 1024;

    /// <summary>Brauzer şəkli göndərməzdən əvvəl bu ölçüyə kiçildir (JPEG) — EXIF də bununla gedir.</summary>
    public const int ImageMaxSide = 1600;

    public static readonly string[] ImageExtensions = { ".jpg", ".jpeg", ".png", ".webp" };

    public static readonly int[] StudentChoices = { 7, 14, 30, 60 };

    /// <summary>Son gün (daxil) → UTC an: həmin günün Bakı vaxtı ilə gecəyarısından sonra elan gizlənir.</summary>
    public static DateTime ExpiresAtFor(DateOnly lastDay) =>
        AzClock.FromAz(lastDay.AddDays(1).ToDateTime(TimeOnly.MinValue));
}

public class AnnouncementListRequest
{
    /// <summary><see cref="AnnouncementSource.University"/> universitet lentidir: rəsmi və müəllim elanları birlikdə.</summary>
    public AnnouncementSource? Source { get; set; }
    public AnnouncementCategory? Category { get; set; }
    public string? Search { get; set; }
    public bool Mine { get; set; }

    /// <summary>Yalnız admin üçün: müddəti bitmiş elanlar da siyahıda olsun.</summary>
    public bool IncludeExpired { get; set; }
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

    /// <summary>Yalnız admin üçün nəzərə alınır — rəsmi universitet elanı. Müəllimin elanı həmişə «Müəllim elanı»dır.</summary>
    public bool Official { get; set; }

    /// <summary>Rəsmi və ya müəllim elanının hədəf fakültəsi; boşdursa bütün tələbələr üçündür.</summary>
    public int? FacultyId { get; set; }

    /// <summary>
    /// Elanın göstərildiyi son gün (Bakı vaxtı, daxil). Tələbə elanında boşdursa standart 30 gün, ən çox 60 gün;
    /// rəsmi və müəllim elanında boşdursa müddətsizdir.
    /// </summary>
    public DateOnly? ExpiresOn { get; set; }
}
