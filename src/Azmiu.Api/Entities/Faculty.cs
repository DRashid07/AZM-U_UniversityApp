using System.ComponentModel.DataAnnotations;

namespace Azmiu.Api.Entities;

public class Faculty
{
    public int Id { get; set; }

    [Required]
    [MaxLength(150)]
    public string Name { get; set; } = string.Empty;

    public int SortOrder { get; set; }

    public ICollection<StudyGroup> Groups { get; set; } = new List<StudyGroup>();
}
