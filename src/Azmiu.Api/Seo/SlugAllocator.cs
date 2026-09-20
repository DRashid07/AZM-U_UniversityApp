using Azmiu.Shared.Seo;

namespace Azmiu.Api.Seo;

/// <summary>
/// Kanonik ünvan üçün unikal slug (V7 SlugAllocator): başlıqdan düzəlir, eynisi varsa sonuna rəqəm əlavə olunur.
/// Slug bir dəfə verilir — başlıq redaktə olunanda dəyişmir ki, paylaşılmış link qırılmasın.
/// </summary>
public static class SlugAllocator
{
    private const int MaxAttempts = 200;

    public static async Task<string> AllocateAsync(
        string? title,
        string fallback,
        Func<string, CancellationToken, Task<bool>> existsAsync,
        CancellationToken ct = default)
    {
        var baseSlug = Slugger.From(title, fallback);
        if (!await existsAsync(baseSlug, ct))
            return baseSlug;

        for (var suffix = 2; suffix <= MaxAttempts; suffix++)
        {
            var candidate = $"{baseSlug}-{suffix}";
            if (!await existsAsync(candidate, ct))
                return candidate;
        }

        // Praktikada bura düşmür; düşsə də ünvan unikal olur.
        return $"{baseSlug}-{Guid.NewGuid():N}"[..Math.Min(baseSlug.Length + 9, Slugger.MaxLength + 8)];
    }
}
