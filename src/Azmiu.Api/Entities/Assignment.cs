using System.ComponentModel.DataAnnotations;

namespace Azmiu.Api.Entities;

/// <summary>Sərbəst iş tapşırığı: müəllim başlıq, izah və son tarix verir, tələbələr ora fayl göndərir.</summary>
public class Assignment
{
    public int Id { get; set; }

    public int CourseId { get; set; }
    public Course? Course { get; set; }

    [Required]
    [MaxLength(150)]
    public string Title { get; set; } = string.Empty;

    [MaxLength(2000)]
    public string? Description { get; set; }

    /// <summary>Son tarix (UTC). Bu andan sonra yeni iş qəbul olunmur və göndərilmiş iş geri götürülmür.</summary>
    public DateTime DueAt { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// «Son tarixə 24 saat qaldı» xatırlatması göndərilib. Müəllim son tarixi dəyişəndə sıfırlanır —
    /// yeni tarix üçün xatırlatma yenidən gedir.
    /// </summary>
    public DateTime? ReminderSentAt { get; set; }

    public ICollection<Submission> Submissions { get; set; } = new List<Submission>();
}
