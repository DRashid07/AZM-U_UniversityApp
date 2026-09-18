using System.ComponentModel.DataAnnotations;

namespace Azmiu.Shared.Dtos.Cloud;

/// <summary>
/// Buludun fayl qaydaları — Api və Web eyni limitləri işlədir (brauzerdə də, serverdə də yoxlanılır).
/// Uzantı ilə yanaşı faylın ilk baytları da yoxlanılır: adı dəyişdirilmiş fayl keçmir.
/// </summary>
public static class CloudLimits
{
    public const long MaterialMaxBytes = 50L * 1024 * 1024;
    public const long SubmissionMaxBytes = 25L * 1024 * 1024;

    /// <summary>Dərs materialı yalnız PDF-dir: hər cihazda eyni açılır və içindəki skript işləmir.</summary>
    public static readonly string[] MaterialExtensions = { ".pdf" };

    /// <summary>Sərbəst iş PDF və ya Word/PowerPoint sənədi kimi göndərilir.</summary>
    public static readonly string[] SubmissionExtensions = { ".pdf", ".docx", ".pptx" };

    public static string Accept(IEnumerable<string> extensions) => string.Join(",", extensions);

    public static string Describe(IEnumerable<string> extensions, long maxBytes) =>
        $"{string.Join(", ", extensions.Select(e => e.TrimStart('.').ToUpperInvariant()))} · ən çox {Size(maxBytes)}";

    /// <summary>1 KB = 1024 B; bir onluq rəqəm (məs. «2,4 MB»).</summary>
    public static string Size(long bytes)
    {
        if (bytes < 1024)
            return $"{bytes} B";

        var units = new[] { "KB", "MB", "GB" };
        double value = bytes;
        var unit = -1;
        do
        {
            value /= 1024;
            unit++;
        } while (value >= 1024 && unit < units.Length - 1);

        return $"{value:0.#} {units[unit]}";
    }
}

/// <summary>Müəllimin bir qrupda apardığı fənn — materiallar və sərbəst iş tapşırıqları buna bağlanır.</summary>
public class CourseDto
{
    public int Id { get; set; }
    public string Subject { get; set; } = string.Empty;
    public int GroupId { get; set; }
    public string GroupCode { get; set; } = string.Empty;
    public string FacultyName { get; set; } = string.Empty;
    public Guid TeacherId { get; set; }
    public string TeacherName { get; set; } = string.Empty;
    public int MaterialCount { get; set; }
    public int AssignmentCount { get; set; }

    /// <summary>Müəllim üçün: yoxlanmamış işlərin sayı. Tələbə üçün: göndərilməmiş açıq tapşırıqların sayı.</summary>
    public int PendingCount { get; set; }

    public DateTime CreatedAt { get; set; }
}

public class CreateCourseRequest
{
    [Required(ErrorMessage = "Fənnin adı vacibdir.")]
    [StringLength(150, MinimumLength = 3, ErrorMessage = "Fənnin adı 3–150 simvol olmalıdır.")]
    public string Subject { get; set; } = string.Empty;

    [Range(1, int.MaxValue, ErrorMessage = "Qrup seçin.")]
    public int GroupId { get; set; }
}

public class UpdateCourseRequest
{
    [Required(ErrorMessage = "Fənnin adı vacibdir.")]
    [StringLength(150, MinimumLength = 3, ErrorMessage = "Fənnin adı 3–150 simvol olmalıdır.")]
    public string Subject { get; set; } = string.Empty;
}

public class UpdateMaterialRequest
{
    [Required(ErrorMessage = "Başlıq vacibdir.")]
    [StringLength(150, MinimumLength = 2, ErrorMessage = "Başlıq 2–150 simvol olmalıdır.")]
    public string Title { get; set; } = string.Empty;
}

public class MaterialDto
{
    public int Id { get; set; }
    public int CourseId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
    public DateTime CreatedAt { get; set; }

    public string SizeText => CloudLimits.Size(SizeBytes);
}

public class AssignmentDto
{
    public int Id { get; set; }
    public int CourseId { get; set; }
    public string Subject { get; set; } = string.Empty;
    public string GroupCode { get; set; } = string.Empty;
    public string TeacherName { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public DateTime DueAt { get; set; }
    public DateTime CreatedAt { get; set; }

    /// <summary>Müəllim üçün: göndərilmiş və yoxlanmış işlərin sayı.</summary>
    public int SubmissionCount { get; set; }
    public int ReviewedCount { get; set; }

    /// <summary>Tələbə üçün: öz işi (yoxdursa null).</summary>
    public SubmissionDto? MySubmission { get; set; }

    public bool IsClosed => DateTime.UtcNow > DueAt;
}

public class CreateAssignmentRequest
{
    [Required(ErrorMessage = "Tapşırığın başlığı vacibdir.")]
    [StringLength(150, MinimumLength = 3, ErrorMessage = "Başlıq 3–150 simvol olmalıdır.")]
    public string Title { get; set; } = string.Empty;

    [StringLength(2000, ErrorMessage = "İzah çox uzundur.")]
    public string? Description { get; set; }

    [Required(ErrorMessage = "Son tarix vacibdir.")]
    public DateTime? DueAt { get; set; }
}

public class SubmissionDto
{
    public int Id { get; set; }
    public int AssignmentId { get; set; }
    public string AssignmentTitle { get; set; } = string.Empty;
    public Guid StudentId { get; set; }
    public string StudentName { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
    public string? Note { get; set; }
    public DateTime CreatedAt { get; set; }

    public bool IsReviewed { get; set; }
    public int? Score { get; set; }
    public string? Feedback { get; set; }
    public DateTime? ReviewedAt { get; set; }

    public string SizeText => CloudLimits.Size(SizeBytes);
}

public class ReviewSubmissionRequest
{
    /// <summary>Sərbəst iş 10 ballıq sistemdədir; boş qoyula bilər (yalnız rəy).</summary>
    [Range(0, 10, ErrorMessage = "Bal 0–10 aralığında olmalıdır.")]
    public int? Score { get; set; }

    [StringLength(1000, ErrorMessage = "Rəy çox uzundur.")]
    public string? Feedback { get; set; }
}

/// <summary>Fənnin tam görünüşü: materiallar və tapşırıqlar bir sorğuda gəlir.</summary>
public class CourseDetailDto
{
    public CourseDto Course { get; set; } = new();
    public List<MaterialDto> Materials { get; set; } = new();
    public List<AssignmentDto> Assignments { get; set; } = new();
}
