using System.ComponentModel.DataAnnotations;
using Azmiu.Shared.Academic;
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

    /// <summary>Dərslərin son günü (daxil). Bundan sonra cədvəl «bu günün dərsləri» kimi göstərilmir.</summary>
    public DateOnly SemesterEnd { get; set; }

    /// <summary>Semestrdəki tədris həftələrinin sayı (1-ci həftədən son günün həftəsinə qədər).</summary>
    public int TotalWeeks { get; set; }

    public DateOnly? ExamStart { get; set; }
    public DateOnly? ExamEnd { get; set; }

    /// <summary><see cref="Date"/> gününün semestrdəki yeri.</summary>
    public SemesterPhase Phase { get; set; }

    /// <summary>Bu və gələn həftəyə düşən bayram/tətil günləri — cədvəl hər iki həftənin tarixlərini göstərir.</summary>
    public List<HolidayDto> Holidays { get; set; } = new();
}

/// <summary>Dərs keçirilməyən gün və ya günlər: bayram, qeyri-iş günü, qısa tətil.</summary>
public class HolidayDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
}

public class CreateHolidayRequest : IValidatableObject
{
    public const int MaxDays = 31;

    [Required(ErrorMessage = "Bayramın adı vacibdir.")]
    [StringLength(100, MinimumLength = 2, ErrorMessage = "Ad 2–100 simvol olmalıdır.")]
    public string Name { get; set; } = string.Empty;

    public DateOnly StartDate { get; set; }

    /// <summary>Boşdursa bir günlük bayramdır.</summary>
    public DateOnly? EndDate { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (StartDate == default)
            yield return new ValidationResult("Başlama tarixini seçin.", new[] { nameof(StartDate) });
        else if (EndDate is { } end && end < StartDate)
            yield return new ValidationResult("Son gün başlama tarixindən əvvəl ola bilməz.", new[] { nameof(EndDate) });
        else if (EndDate is { } last && last.DayNumber - StartDate.DayNumber + 1 > MaxDays)
            yield return new ValidationResult($"Bir qeyd ən çox {MaxDays} gün ola bilər.", new[] { nameof(EndDate) });
    }
}

public class LessonDto
{
    public int Id { get; set; }
    public int GroupId { get; set; }

    /// <summary>Müəllimin cədvəlində dərsin hansı qrupa aid olduğu görünsün deyə.</summary>
    public string? GroupCode { get; set; }

    public int DayOfWeek { get; set; }
    public int PairNumber { get; set; }
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }
    public string Subject { get; set; } = string.Empty;
    public string? Teacher { get; set; }

    /// <summary>Dərsə bağlanmış müəllim hesabı — dərs həmin müəllimin öz cədvəlində görünür.</summary>
    public Guid? TeacherId { get; set; }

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

/// <summary>Müəllimin bütün qruplardakı dərsləri.</summary>
public class TeacherScheduleDto
{
    public string TeacherName { get; set; } = string.Empty;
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

    /// <summary>Müəllim hesabı. Seçilibsə və <see cref="Teacher"/> boşdursa, cədvəldə hesabdakı ad yazılır.</summary>
    public Guid? TeacherId { get; set; }

    [StringLength(60, ErrorMessage = "Otaq ən çox 60 simvol ola bilər.")]
    public string? Room { get; set; }

    public LessonType LessonType { get; set; }
    public WeekType WeekType { get; set; }
}

/// <summary>
/// Cədvəl faylının (Excel və ya CSV) yoxlanışı və idxalı. Xəta varsa heç nə yazılmır — admin əvvəlcə
/// «Yoxla» ilə nəticəni görür, sonra eyni faylı tətbiq edir.
/// </summary>
public class ScheduleImportResultDto
{
    /// <summary>true — dərslər bazaya yazıldı; false — yalnız yoxlama (və ya xəta var).</summary>
    public bool Applied { get; set; }

    public int Rows { get; set; }

    /// <summary>Yaradılan (yoxlamada: yaradılacaq) dərslər.</summary>
    public int Created { get; set; }

    /// <summary>«Qrupların cədvəlini əvəz et» rejimində silinən (silinəcək) köhnə dərslər.</summary>
    public int Removed { get; set; }

    public List<string> Groups { get; set; } = new();

    /// <summary>Portalda olmayan, fayldakı «Fakültə» və «Kurs» sütunlarına görə yaradılan (yaradılacaq) qruplar.</summary>
    public List<string> NewGroups { get; set; } = new();

    public List<ImportErrorDto> Errors { get; set; } = new();
}

/// <summary>Eyni vaxtda eyni otaq və ya eyni müəllim — iki fərqli qrupun dərsində (axın deyil).</summary>
public class ScheduleConflictDto
{
    /// <summary><c>room</c> və ya <c>teacher</c>.</summary>
    public string Kind { get; set; } = string.Empty;

    /// <summary>Toqquşan otaq və ya müəllim.</summary>
    public string Subject { get; set; } = string.Empty;

    public string First { get; set; } = string.Empty;
    public string Second { get; set; } = string.Empty;
    public int FirstGroupId { get; set; }
    public int SecondGroupId { get; set; }
}

public class ImportErrorDto
{
    /// <summary>Fayldakı sətir nömrəsi (başlıq 1-ci sətirdir).</summary>
    public int Row { get; set; }

    public string Message { get; set; } = string.Empty;
}

public class CopyScheduleRequest
{
    [Range(1, int.MaxValue, ErrorMessage = "Mənbə qrupu seçin.")]
    public int SourceGroupId { get; set; }

    [MinLength(1, ErrorMessage = "Ən azı bir hədəf qrup seçin.")]
    public List<int> TargetGroupIds { get; set; } = new();

    /// <summary>true — hədəf qrupların mövcud cədvəli silinir; false — toqquşan para varsa heç nə köçürülmür.</summary>
    public bool Replace { get; set; }
}

public class CopyScheduleResultDto
{
    public int Copied { get; set; }
    public int Removed { get; set; }
    public List<string> TargetGroups { get; set; } = new();
}

public class SemesterSettingsDto : IValidatableObject
{
    /// <summary>Semestr bundan uzun ola bilməz — tarixin səhv yazılmasını (məs. il) tutmaq üçün.</summary>
    public const int MaxWeeks = 30;

    [Required(ErrorMessage = "Semestr adı vacibdir.")]
    [StringLength(80, ErrorMessage = "Semestr adı ən çox 80 simvol ola bilər.")]
    public string Title { get; set; } = string.Empty;

    public DateOnly StartDate { get; set; }

    /// <summary>Dərslərin son günü (daxil).</summary>
    public DateOnly EndDate { get; set; }

    /// <summary>Semestrin ilk həftəsi — Upper və ya Lower.</summary>
    public WeekType FirstWeek { get; set; } = WeekType.Upper;

    /// <summary>İmtahan sessiyası — istəyə bağlıdır, amma verilirsə hər iki tarix lazımdır.</summary>
    public DateOnly? ExamStartDate { get; set; }
    public DateOnly? ExamEndDate { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (StartDate == default)
            yield return new ValidationResult("Başlama tarixini seçin.", new[] { nameof(StartDate) });

        if (EndDate <= StartDate)
            yield return new ValidationResult("Dərslərin son günü başlama tarixindən sonra olmalıdır.", new[] { nameof(EndDate) });
        else if (SemesterCalendar.WeekIndex(StartDate, EndDate) + 1 > MaxWeeks)
            yield return new ValidationResult($"Semestr ən çox {MaxWeeks} həftə ola bilər — tarixləri yoxlayın.", new[] { nameof(EndDate) });

        if (ExamStartDate is null != ExamEndDate is null)
            yield return new ValidationResult("İmtahan sessiyasının həm başlanğıcını, həm də sonunu seçin (və ya hər ikisini boş qoyun).",
                new[] { ExamStartDate is null ? nameof(ExamStartDate) : nameof(ExamEndDate) });
        else if (ExamStartDate is { } examStart && ExamEndDate is { } examEnd)
        {
            if (examEnd < examStart)
                yield return new ValidationResult("Sessiyanın sonu başlanğıcından əvvəl ola bilməz.", new[] { nameof(ExamEndDate) });
            else if (examStart <= EndDate)
                yield return new ValidationResult("İmtahan sessiyası dərslər bitdikdən sonra başlamalıdır.", new[] { nameof(ExamStartDate) });
            else if (examEnd.DayNumber - examStart.DayNumber + 1 > 90)
                yield return new ValidationResult("İmtahan sessiyası ən çox 90 gün ola bilər.", new[] { nameof(ExamEndDate) });
        }
    }
}
