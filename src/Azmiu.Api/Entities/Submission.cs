using System.ComponentModel.DataAnnotations;

namespace Azmiu.Api.Entities;

/// <summary>
/// Tələbənin bir tapşırığa göndərdiyi sərbəst iş. Hər tapşırıq üçün bir tələbədən bir iş olur —
/// son tarixə qədər yenisi köhnəsini əvəz edir (köhnə fayl anbardan silinir).
/// </summary>
public class Submission
{
    public int Id { get; set; }

    public int AssignmentId { get; set; }
    public Assignment? Assignment { get; set; }

    public Guid StudentId { get; set; }
    public ApplicationUser? Student { get; set; }

    /// <summary>Anbardakı yol — <c>courses/{courseId}/assignments/{assignmentId}/{guid}{uzantı}</c>.</summary>
    [Required]
    [MaxLength(300)]
    public string StoragePath { get; set; } = string.Empty;

    [Required]
    [MaxLength(200)]
    public string FileName { get; set; } = string.Empty;

    [MaxLength(120)]
    public string ContentType { get; set; } = string.Empty;

    public long SizeBytes { get; set; }

    /// <summary>Tələbənin müəllimə qısa qeydi (könüllü).</summary>
    [MaxLength(1000)]
    public string? Note { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public bool IsReviewed { get; set; }

    /// <summary>10 ballıq sistem; müəllim yalnız rəy yazıb balı boş qoya bilər.</summary>
    public int? Score { get; set; }

    [MaxLength(1000)]
    public string? Feedback { get; set; }

    public DateTime? ReviewedAt { get; set; }

    public Guid? ReviewedById { get; set; }
}
