using System.ComponentModel.DataAnnotations;

namespace Azmiu.Api.Entities;

public class StudyGroup
{
    public int Id { get; set; }

    [Required]
    [MaxLength(30)]
    public string Code { get; set; } = string.Empty;

    public int Course { get; set; } = 1;

    public int FacultyId { get; set; }
    public Faculty? Faculty { get; set; }

    public ICollection<Lesson> Lessons { get; set; } = new List<Lesson>();
}
