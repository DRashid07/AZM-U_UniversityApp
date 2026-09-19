using Azmiu.Shared.Dtos.Cloud;

namespace Azmiu.Api.Storage;

public sealed record UploadCheck(bool Succeeded, string? Error, string Extension = "", string ContentType = "", string FileName = "")
{
    public static UploadCheck Fail(string error) => new(false, error);

    public static UploadCheck Ok(string extension, string contentType, string fileName) =>
        new(true, null, extension, contentType, fileName);
}

/// <summary>
/// Yüklənən faylın yoxlanması: uzantı, ölçü və faylın ilk baytları. Uzantıya inanmaq kifayət deyil —
/// .exe faylı .pdf adlandırıla bilər, ona görə imza da yoxlanılır və content type uzantıdan təyin olunur
/// (brauzerin göndərdiyi content type saxlanılmır).
/// </summary>
public static class UploadRules
{
    /// <summary>WebP-nin imzası 12 baytdır («RIFF», ölçü, «WEBP»).</summary>
    public const int SignatureLength = 12;

    /// <summary>Bazadakı sütun 200 simvoldur.</summary>
    private const int MaxFileNameLength = 200;

    private static readonly Dictionary<string, string> ContentTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        [".pdf"] = "application/pdf",
        [".docx"] = "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
        [".pptx"] = "application/vnd.openxmlformats-officedocument.presentationml.presentation",
        [".jpg"] = "image/jpeg",
        [".jpeg"] = "image/jpeg",
        [".png"] = "image/png",
        [".webp"] = "image/webp"
    };

    public static UploadCheck Validate(string? fileName, long size, ReadOnlySpan<byte> head, IReadOnlyList<string> allowedExtensions, long maxBytes)
    {
        if (size <= 0)
            return UploadCheck.Fail("Fayl boşdur.");

        if (size > maxBytes)
            return UploadCheck.Fail($"Fayl {CloudLimits.Size(maxBytes)} həddini aşır ({CloudLimits.Size(size)}).");

        var safeName = SafeFileName(fileName);
        if (safeName is null)
            return UploadCheck.Fail("Faylın adı oxunmadı.");

        var extension = Path.GetExtension(safeName).ToLowerInvariant();
        if (!allowedExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase))
            return UploadCheck.Fail($"Yalnız bu formatlar qəbul olunur: {string.Join(", ", allowedExtensions)}.");

        if (!SignatureMatches(extension, head))
            return UploadCheck.Fail("Faylın içindəkilər uzantısına uyğun gəlmir.");

        return UploadCheck.Ok(extension, ContentTypes[extension], safeName);
    }

    /// <summary>Yol hissələri atılır, qalan ad təhlükəsiz simvollara endirilir və 200 simvola qədər kəsilir.</summary>
    public static string? SafeFileName(string? fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName))
            return null;

        var name = Path.GetFileName(fileName.Replace('\\', '/')).Trim();
        if (name.Length == 0)
            return null;

        var cleaned = new string(name.Select(c => char.IsControl(c) || Path.GetInvalidFileNameChars().Contains(c) ? '_' : c).ToArray());
        if (cleaned.Length > MaxFileNameLength)
        {
            // Uzantının özü çox uzundursa (məs. 300 simvolluq "nöqtəli quyruq") adın sonu sadəcə kəsilir —
            // əks halda kəsim uzunluğu mənfi olur. Uzantı yoxlaması onsuz da ayrıca aparılır.
            var extension = Path.GetExtension(cleaned);
            cleaned = extension.Length < MaxFileNameLength
                ? cleaned[..(MaxFileNameLength - extension.Length)] + extension
                : cleaned[..MaxFileNameLength];
        }

        return cleaned.Trim('.', ' ').Length == 0 ? null : cleaned;
    }

    private static bool SignatureMatches(string extension, ReadOnlySpan<byte> head) => extension switch
    {
        ".pdf" => StartsWith(head, 0x25, 0x50, 0x44, 0x46),
        // docx və pptx ZIP konteynerdir.
        ".docx" or ".pptx" => StartsWith(head, 0x50, 0x4B, 0x03, 0x04),
        ".jpg" or ".jpeg" => StartsWith(head, 0xFF, 0xD8, 0xFF),
        ".png" => StartsWith(head, 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A),
        ".webp" => StartsWith(head, 0x52, 0x49, 0x46, 0x46) && head.Length >= 12 && head[8..12].SequenceEqual("WEBP"u8),
        _ => false
    };

    private static bool StartsWith(ReadOnlySpan<byte> head, params byte[] signature) =>
        head.Length >= signature.Length && head[..signature.Length].SequenceEqual(signature);
}
