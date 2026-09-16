using System.ComponentModel.DataAnnotations;
using Azmiu.Shared.Enums;

namespace Azmiu.Api.Entities;

/// <summary>Cədvəldə bir para: qrup, gün, para nömrəsi və hansı həftədə keçirildiyi.</summary>
public class Lesson
{
    public int Id { get; set; }

    public int GroupId { get; set; }
    public StudyGroup? Group { get; set; }

    /// <summary>1 = bazar ertəsi … 6 = şənbə.</summary>
    public int DayOfWeek { get; set; }

    public int PairNumber { get; set; }
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }

    [Required]
    [MaxLength(150)]
    public string Subject { get; set; } = string.Empty;

    [MaxLength(120)]
    public string? Teacher { get; set; }

    [MaxLength(60)]
    public string? Room { get; set; }

    public LessonType LessonType { get; set; }
    public WeekType WeekType { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
