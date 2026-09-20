using System.Globalization;
using System.Text;

namespace Azmiu.Shared.Seo;

/// <summary>
/// Ünvanlarda görünən slug (V7 Slugger): «İT-26-1» → <c>it-26-1</c>, «Payız semestrinin cədvəli» →
/// <c>payiz-semestrinin-cedveli</c>. Azərbaycan hərfləri əvvəlcə açıq şəkildə çevrilir — <c>ToLowerInvariant</c>
/// «İ» və «Ə» hərflərini itirir.
/// </summary>
public static class Slugger
{
    public const int MaxLength = 80;

    public static string From(string? text, string fallback = "elan")
    {
        if (string.IsNullOrWhiteSpace(text))
            return fallback;

        var lowered = text.Trim()
            .Replace("İ", "i")
            .Replace("I", "i")
            .Replace("ı", "i")
            .Replace("Ə", "e")
            .Replace("ə", "e")
            .Replace("Ğ", "g")
            .Replace("ğ", "g")
            .Replace("Ş", "s")
            .Replace("ş", "s")
            .Replace("Ç", "c")
            .Replace("ç", "c")
            .Replace("Ö", "o")
            .Replace("ö", "o")
            .Replace("Ü", "u")
            .Replace("ü", "u")
            .ToLowerInvariant();

        var normalized = lowered.Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(normalized.Length);
        var pendingSeparator = false;

        foreach (var ch in normalized)
        {
            // Qalan diakritikləri (məs. «é») atırıq — hərfin özü artıq yazılıb.
            if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark)
                continue;

            if (ch is >= 'a' and <= 'z' or >= '0' and <= '9')
            {
                if (pendingSeparator && builder.Length > 0)
                    builder.Append('-');

                pendingSeparator = false;
                builder.Append(ch);
            }
            else
            {
                pendingSeparator = true;
            }
        }

        var slug = builder.ToString();
        if (slug.Length > MaxLength)
        {
            slug = slug[..MaxLength];
            var lastDash = slug.LastIndexOf('-');
            if (lastDash > MaxLength / 3)
                slug = slug[..lastDash];
        }

        if (slug.Length == 0)
            return fallback;

        // Tam rəqəmli slug köhnə id-li ünvanlarla (/announcements/12) qarışır — sonluq əlavə olunur.
        return slug.All(char.IsAsciiDigit) ? $"{slug}-{fallback}" : slug;
    }

    /// <summary>Ünvandan gələn slug: yalnız kiçik hərf, rəqəm və tire. Bazaya sorğu göndərməzdən əvvəl yoxlanılır.</summary>
    public static bool IsWellFormed(string? slug) =>
        !string.IsNullOrWhiteSpace(slug)
        && slug.Length <= MaxLength + 8
        && slug.All(c => c is >= 'a' and <= 'z' or >= '0' and <= '9' or '-');
}
