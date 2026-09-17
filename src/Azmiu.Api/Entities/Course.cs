using System.ComponentModel.DataAnnotations;

namespace Azmiu.Api.Entities;

/// <summary>
/// Müəllimin bir qrupda apardığı fənn. Bulud bölməsindəki hər şey (materiallar, sərbəst iş tapşırıqları)
/// buna bağlıdır: qrupun tələbələri fənni görür, müəllim isə yalnız öz fənnini idarə edir.
/// </summary>
public class Course
{
    public int Id { get; set; }

    public Guid TeacherId { get; set; }
    public ApplicationUser? Teacher { get; set; }

    public int GroupId { get; set; }
    public StudyGroup? Group { get; set; }

    [Required]
    [MaxLength(150)]
    public string Subject { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<CourseMaterial> Materials { get; set; } = new List<CourseMaterial>();
    public ICollection<Assignment> Assignments { get; set; } = new List<Assignment>();
}
