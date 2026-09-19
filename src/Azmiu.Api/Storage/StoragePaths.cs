namespace Azmiu.Api.Storage;

/// <summary>
/// Anbardakı yollar yalnız burada qurulur. Yol heç vaxt istifadəçinin yazdığı addan düzəlmir:
/// fayl adı ayrıca sahədə saxlanılır, anbarda isə təsadüfi ad durur.
/// </summary>
public static class StoragePaths
{
    public static string Course(int courseId) => $"courses/{courseId}";

    public static string Material(int courseId, string extension) =>
        $"{Course(courseId)}/materials/{Guid.NewGuid():N}{extension}";

    public static string AssignmentFolder(int courseId, int assignmentId) =>
        $"{Course(courseId)}/assignments/{assignmentId}";

    public static string Submission(int courseId, int assignmentId, string extension) =>
        $"{AssignmentFolder(courseId, assignmentId)}/{Guid.NewGuid():N}{extension}";

    public static string AnnouncementFolder(int announcementId) => $"announcements/{announcementId}";

    /// <summary>Hər yükləmədə yeni ad — köhnə şəklin keşlənmiş nüsxəsi yenisinin yerinə göstərilmir.</summary>
    public static string AnnouncementImage(int announcementId, string extension) =>
        $"{AnnouncementFolder(announcementId)}/{Guid.NewGuid():N}{extension}";

    /// <summary>
    /// Anbar sürücüsünün son qoruyucusu: yol nisbi olmalı, <c>..</c>, kök işarəsi və sürücü hərfi daşımamalıdır
    /// (bazadakı yol pozulsa belə fayl sistemindən kənara çıxılmasın).
    /// </summary>
    public static bool IsSafe(string? relativePath)
    {
        if (string.IsNullOrWhiteSpace(relativePath))
            return false;

        if (relativePath.StartsWith('/') || relativePath.StartsWith('\\') || relativePath.Contains(':'))
            return false;

        var segments = relativePath.Split('/', StringSplitOptions.None);
        return segments.Length > 0 && segments.All(segment =>
            segment.Length > 0 &&
            segment != "." &&
            segment != ".." &&
            !segment.Contains('\\') &&
            segment.IndexOfAny(Path.GetInvalidFileNameChars()) < 0);
    }
}
