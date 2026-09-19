using System.ComponentModel.DataAnnotations;
using Azmiu.Shared.Enums;

namespace Azmiu.Shared.Dtos.SiteContent;

/// <summary>
/// Ana səhifənin admin paneldən dəyişən məzmunu (V7 SiteContent kimi): mətnlər, xidmət kartları, «Haqqımızda»
/// blokları, rəylər, FAQ və bazadan hesablanan rəqəmlər. Qonaq üçün eyni cavabdır — API onu keşləyir.
/// </summary>
public class HomeContentDto
{
    public SiteTextsDto Texts { get; set; } = SiteTextsDefaults.Create();
    public List<ServiceCardDto> Services { get; set; } = new();
    public List<AboutBlockDto> About { get; set; } = new();
    public List<TestimonialDto> Testimonials { get; set; } = new();
    public List<FaqItemDto> Faq { get; set; } = new();
    public HomeStatsDto Stats { get; set; } = new();
}

/// <summary>Admin paneli: bütün məzmun, gizlədilmiş (IsActive = false) elementlər də.</summary>
public class SiteContentAdminDto
{
    public SiteTextsDto Texts { get; set; } = SiteTextsDefaults.Create();
    public List<ServiceCardDto> Services { get; set; } = new();
    public List<AboutBlockDto> About { get; set; } = new();
    public List<TestimonialDto> Testimonials { get; set; } = new();
    public List<FaqItemDto> Faq { get; set; } = new();
}

/// <summary>Bazadan sayılan rəqəmlər — uydurma statistika yoxdur, sıfır olan göstərilmir.</summary>
public class HomeStatsDto
{
    public int Faculties { get; set; }
    public int Groups { get; set; }
    public int Students { get; set; }
    public int Announcements { get; set; }
}

/// <summary>
/// Bölmələrin başlıqları və mətnləri. Hər xassə bazada ayrıca açar-dəyərdir (SiteSetting); yazılmayan açar
/// <see cref="SiteTextsDefaults"/>-dan gəlir. «Vurğulanan söz» başlıqda varsa, rəngli yazılır.
/// </summary>
public class SiteTextsDto
{
    [Required(ErrorMessage = "Hero-nun üst yazısı vacibdir.")]
    [StringLength(120, ErrorMessage = "Üst yazı ən çox 120 simvol olmalıdır.")]
    public string HeroEyebrow { get; set; } = string.Empty;

    [Required(ErrorMessage = "Hero başlığı vacibdir.")]
    [StringLength(120, ErrorMessage = "Başlıq ən çox 120 simvol olmalıdır.")]
    public string HeroTitle { get; set; } = string.Empty;

    [StringLength(60, ErrorMessage = "Vurğulanan söz ən çox 60 simvol olmalıdır.")]
    public string HeroHighlight { get; set; } = string.Empty;

    [Required(ErrorMessage = "Hero mətni vacibdir.")]
    [StringLength(400, ErrorMessage = "Hero mətni ən çox 400 simvol olmalıdır.")]
    public string HeroDescription { get; set; } = string.Empty;

    [Required(ErrorMessage = "Xidmətlər bölməsinin üst yazısı vacibdir.")]
    [StringLength(40, ErrorMessage = "Üst yazı ən çox 40 simvol olmalıdır.")]
    public string ServicesKicker { get; set; } = string.Empty;

    [Required(ErrorMessage = "Xidmətlər bölməsinin başlığı vacibdir.")]
    [StringLength(120, ErrorMessage = "Başlıq ən çox 120 simvol olmalıdır.")]
    public string ServicesTitle { get; set; } = string.Empty;

    [StringLength(300, ErrorMessage = "Alt yazı ən çox 300 simvol olmalıdır.")]
    public string ServicesSubtitle { get; set; } = string.Empty;

    [Required(ErrorMessage = "«Haqqımızda» bölməsinin üst yazısı vacibdir.")]
    [StringLength(40, ErrorMessage = "Üst yazı ən çox 40 simvol olmalıdır.")]
    public string AboutKicker { get; set; } = string.Empty;

    [Required(ErrorMessage = "«Haqqımızda» başlığı vacibdir.")]
    [StringLength(120, ErrorMessage = "Başlıq ən çox 120 simvol olmalıdır.")]
    public string AboutTitle { get; set; } = string.Empty;

    [StringLength(60, ErrorMessage = "Vurğulanan söz ən çox 60 simvol olmalıdır.")]
    public string AboutHighlight { get; set; } = string.Empty;

    [Required(ErrorMessage = "«Haqqımızda» mətni vacibdir.")]
    [StringLength(1000, ErrorMessage = "Mətn ən çox 1000 simvol olmalıdır.")]
    public string AboutText { get; set; } = string.Empty;

    [Required(ErrorMessage = "Rəylər bölməsinin başlığı vacibdir.")]
    [StringLength(120, ErrorMessage = "Başlıq ən çox 120 simvol olmalıdır.")]
    public string TestimonialsTitle { get; set; } = string.Empty;

    [StringLength(300, ErrorMessage = "Alt yazı ən çox 300 simvol olmalıdır.")]
    public string TestimonialsSubtitle { get; set; } = string.Empty;

    [Required(ErrorMessage = "FAQ bölməsinin başlığı vacibdir.")]
    [StringLength(120, ErrorMessage = "Başlıq ən çox 120 simvol olmalıdır.")]
    public string FaqTitle { get; set; } = string.Empty;

    [StringLength(300, ErrorMessage = "Alt yazı ən çox 300 simvol olmalıdır.")]
    public string FaqSubtitle { get; set; } = string.Empty;

    [Required(ErrorMessage = "Aşağı çağırışın başlığı vacibdir.")]
    [StringLength(120, ErrorMessage = "Başlıq ən çox 120 simvol olmalıdır.")]
    public string CtaTitle { get; set; } = string.Empty;

    [StringLength(300, ErrorMessage = "Mətn ən çox 300 simvol olmalıdır.")]
    public string CtaText { get; set; } = string.Empty;
}

/// <summary>Linklər portalın öz səhifəsi (<c>/schedule</c>) və ya https ünvanıdır — <c>javascript:</c> keçmir.</summary>
public static class SiteContentRules
{
    public const string LinkPattern = @"^(/(?!/)[^\s]*|https://[^\s]+)$";
    public const string LinkError = "Link portalın səhifəsi (/schedule kimi) və ya https:// ilə başlayan ünvan olmalıdır.";

    /// <summary>Font Awesome sinfi: «fa-solid fa-bullhorn» — CSS-ə başqa sinif yazılmasın.</summary>
    public const string IconPattern = @"^fa-(solid|regular|brands) fa-[a-z0-9-]+$";
    public const string IconError = "İkon «fa-solid fa-bullhorn» formatında olmalıdır.";

    /// <summary>Kartın üstünlük nişanları: sətirbəsətir, ən çox bu qədər göstərilir.</summary>
    public const int MaxPoints = 3;

    public static IReadOnlyList<string> Points(string? text) =>
        (text ?? string.Empty).Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Take(MaxPoints)
            .ToList();
}

/// <summary>Siyahı elementlərinin ortaq hissəsi — admin paneldəki ümumi redaktor sıra və görünməni bununla idarə edir.</summary>
public interface ISiteItemDto
{
    int Id { get; set; }
    int SortOrder { get; set; }
    bool IsActive { get; set; }
}

public class ServiceCardDto : ISiteItemDto
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Kartın qısa adı vacibdir.")]
    [StringLength(30, ErrorMessage = "Qısa ad ən çox 30 simvol olmalıdır.")]
    public string Label { get; set; } = string.Empty;

    [Required(ErrorMessage = "Başlıq vacibdir.")]
    [StringLength(90, ErrorMessage = "Başlıq ən çox 90 simvol olmalıdır.")]
    public string Title { get; set; } = string.Empty;

    [Required(ErrorMessage = "Mətn vacibdir.")]
    [StringLength(400, ErrorMessage = "Mətn ən çox 400 simvol olmalıdır.")]
    public string Text { get; set; } = string.Empty;

    /// <summary>Hər sətir bir nişandır (ən çox 3).</summary>
    [StringLength(200, ErrorMessage = "Nişanlar ən çox 200 simvol olmalıdır.")]
    public string? Points { get; set; }

    [Required(ErrorMessage = "Düymənin yazısı vacibdir.")]
    [StringLength(40, ErrorMessage = "Düymənin yazısı ən çox 40 simvol olmalıdır.")]
    public string ButtonLabel { get; set; } = string.Empty;

    [Required(ErrorMessage = "Link vacibdir.")]
    [StringLength(300, ErrorMessage = "Link ən çox 300 simvol olmalıdır.")]
    [RegularExpression(SiteContentRules.LinkPattern, ErrorMessage = SiteContentRules.LinkError)]
    public string LinkUrl { get; set; } = string.Empty;

    [Required(ErrorMessage = "İkon vacibdir.")]
    [StringLength(60)]
    [RegularExpression(SiteContentRules.IconPattern, ErrorMessage = SiteContentRules.IconError)]
    public string Icon { get; set; } = "fa-solid fa-star";

    public SiteTone Tone { get; set; }
    public ServiceVisual Visual { get; set; }

    [Range(0, 999, ErrorMessage = "Sıra 0 və 999 arasında olmalıdır.")]
    public int SortOrder { get; set; }

    public bool IsActive { get; set; } = true;
}

public class AboutBlockDto : ISiteItemDto
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Başlıq vacibdir.")]
    [StringLength(80, ErrorMessage = "Başlıq ən çox 80 simvol olmalıdır.")]
    public string Title { get; set; } = string.Empty;

    [Required(ErrorMessage = "Mətn vacibdir.")]
    [StringLength(500, ErrorMessage = "Mətn ən çox 500 simvol olmalıdır.")]
    public string Text { get; set; } = string.Empty;

    [Required(ErrorMessage = "İkon vacibdir.")]
    [StringLength(60)]
    [RegularExpression(SiteContentRules.IconPattern, ErrorMessage = SiteContentRules.IconError)]
    public string Icon { get; set; } = "fa-solid fa-circle-info";

    [Range(0, 999, ErrorMessage = "Sıra 0 və 999 arasında olmalıdır.")]
    public int SortOrder { get; set; }

    public bool IsActive { get; set; } = true;
}

/// <summary>Tələbə və ya müəllimin rəyi. Əvvəlcədən doldurulmur — uydurma rəy olmasın; admin real rəy əlavə edir.</summary>
public class TestimonialDto : ISiteItemDto
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Ad vacibdir.")]
    [StringLength(100, ErrorMessage = "Ad ən çox 100 simvol olmalıdır.")]
    public string AuthorName { get; set; } = string.Empty;

    /// <summary>Məs. «İT-26-1 qrupunun tələbəsi».</summary>
    [StringLength(100, ErrorMessage = "Vəzifə ən çox 100 simvol olmalıdır.")]
    public string? Role { get; set; }

    [Required(ErrorMessage = "Rəyin mətni vacibdir.")]
    [StringLength(500, ErrorMessage = "Rəy ən çox 500 simvol olmalıdır.")]
    public string Text { get; set; } = string.Empty;

    [Range(0, 999, ErrorMessage = "Sıra 0 və 999 arasında olmalıdır.")]
    public int SortOrder { get; set; }

    public bool IsActive { get; set; } = true;
}

public class FaqItemDto : ISiteItemDto
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Sual vacibdir.")]
    [StringLength(200, ErrorMessage = "Sual ən çox 200 simvol olmalıdır.")]
    public string Question { get; set; } = string.Empty;

    [Required(ErrorMessage = "Cavab vacibdir.")]
    [StringLength(1000, ErrorMessage = "Cavab ən çox 1000 simvol olmalıdır.")]
    public string Answer { get; set; } = string.Empty;

    [Range(0, 999, ErrorMessage = "Sıra 0 və 999 arasında olmalıdır.")]
    public int SortOrder { get; set; }

    public bool IsActive { get; set; } = true;
}
