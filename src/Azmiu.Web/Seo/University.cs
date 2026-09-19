namespace Azmiu.Web.Seo;

/// <summary>
/// Universitetin rəsmi əlaqə məlumatı (www.azmiu.edu.az-ın alt hissəsi, 2026-cı il) — footer, əlaqə səhifəsi
/// və axtarış sistemləri üçün eyni mənbə. Dəyişəndə yalnız burada yenilənir.
/// </summary>
public static class University
{
    public const string Name = "Azərbaycan Memarlıq və İnşaat Universiteti";
    public const string ShortName = "AZMİU";
    public const string PortalName = "AZMİU Tələbə Portalı";

    public const string Phone = "(+994 12) 539 10 45";
    public const string PhoneHref = "tel:+994125391045";
    public const string Email = "info@azmiu.edu.az";
    public const string Address = "Ayna Sultanova küçəsi 11, Bakı";
    public const string Website = "https://www.azmiu.edu.az";
    public const string WebsiteLabel = "azmiu.edu.az";
    public const string Hours = "B.e. – Cümə: 09:00 – 18:00";

    /// <summary>Universitetin xəritədəki yeri (ünvanla axtarış — koordinat saxlanılmır).</summary>
    public const string MapUrl = "https://www.google.com/maps/search/?api=1&query=Ayna+Sultanova+11%2C+Bak%C4%B1";

    public static readonly (string Name, string Icon, string Url)[] Social =
    {
        ("Facebook", "fa-brands fa-facebook-f", "https://www.facebook.com/azmiueduaz"),
        ("Instagram", "fa-brands fa-instagram", "https://www.instagram.com/azmiu_eduaz/"),
        ("YouTube", "fa-brands fa-youtube", "https://www.youtube.com/c/AzM%C4%B0UTv"),
        ("LinkedIn", "fa-brands fa-linkedin-in", "https://www.linkedin.com/school/azuac")
    };

    public const string DefaultDescription =
        "AZMİU tələbə portalı: qrupların dərs cədvəli, üst və alt həftə, universitet və tələbə elanları, dərs materialları və sərbəst işlər bir yerdə.";

    /// <summary>Link önizləməsinin standart şəkli (1200×630).</summary>
    public const string DefaultImage = "/icons/og-image.jpg";
}
