using System.ComponentModel.DataAnnotations;
using Azmiu.Shared.Dtos.Academic;
using Azmiu.Shared.Enums;

namespace Azmiu.Shared.Dtos.Schedule;

public class WeekInfoDto
{
    public DateOnly Date { get; set; }
    public WeekType WeekType { get; set; }
    public int WeekNumber { get; set; }
    public DateOnly WeekStart { get; set; }
    public DateOnly WeekEnd { get; set; }
    public string SemesterTitle { get; set; } = string.Empty;
    public DateOnly SemesterStart { get; set; }
}

public class LessonDto
{
    public int Id { get; set; }
    public int GroupId { get; set; }
    public int DayOfWeek { get; set; }
    public int PairNumber { get; set; }
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }
    public string Subject { get; set; } = string.Empty;
    public string? Teacher { get; set; }
    public string? Room { get; set; }
    public LessonType LessonType { get; set; }
    public WeekType WeekType { get; set; }
}

public class GroupScheduleDto
{
    public GroupDto Group { get; set; } = new();
    public WeekInfoDto Week { get; set; } = new();
    public List<LessonDto> Lessons { get; set; } = new();
}

public class LessonUpsertRequest
{
    [Range(1, int.MaxValue, ErrorMessage = "Qrup seçin.")]
    public int GroupId { get; set; }

    [Range(1, 6, ErrorMessage = "Gün bazar ertəsi–şənbə arası olmalıdır.")]
    public int DayOfWeek { get; set; } = 1;

    [Range(1, 6, ErrorMessage = "Para nömrəsi 1–6 arası olmalıdır.")]
    public int PairNumber { get; set; } = 1;

    public TimeOnly StartTime { get; set; } = new(8, 30);
    public TimeOnly EndTime { get; set; } = new(9, 50);

    [Required(ErrorMessage = "Fənn adı vacibdir.")]
    [StringLength(150, ErrorMessage = "Fənn adı ən çox 150 simvol ola bilər.")]
    public string Subject { get; set; } = string.Empty;

    [StringLength(120, ErrorMessage = "Müəllim adı ən çox 120 simvol ola bilər.")]
    public string? Teacher { get; set; }

    [StringLength(60, ErrorMessage = "Otaq ən çox 60 simvol ola bilər.")]
    public string? Room { get; set; }

    public LessonType LessonType { get; set; }
    public WeekType WeekType { get; set; }
}

public class SemesterSettingsDto
{
    [Required(ErrorMessage = "Semestr adı vacibdir.")]
    [StringLength(80, ErrorMessage = "Semestr adı ən çox 80 simvol ola bilər.")]
    public string Title { get; set; } = string.Empty;

    public DateOnly StartDate { get; set; }

    /// <summary>Semestrin ilk həftəsi — Upper və ya Lower.</summary>
    public WeekType FirstWeek { get; set; } = WeekType.Upper;
}
