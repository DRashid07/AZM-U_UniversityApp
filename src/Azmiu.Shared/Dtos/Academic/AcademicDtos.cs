using System.ComponentModel.DataAnnotations;

namespace Azmiu.Shared.Dtos.Academic;

public class FacultyDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public List<GroupDto> Groups { get; set; } = new();
}

public class GroupDto
{
    public int Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public int Course { get; set; }
    public int FacultyId { get; set; }
    public string FacultyName { get; set; } = string.Empty;
    public int LessonCount { get; set; }
}

/// <summary>
/// Qrup silinəndə birlikdə gedənlər (admin təsdiqdən əvvəl görür): dərslər, bulud fənləri və onların
/// materialları, tapşırıqları, tələbələrin göndərdiyi işlər. Tələbə hesabları silinmir, qrupsuz qalır.
/// </summary>
public class GroupUsageDto
{
    public int GroupId { get; set; }
    public string Code { get; set; } = string.Empty;
    public int Lessons { get; set; }
    public int Students { get; set; }
    public int Courses { get; set; }
    public int Materials { get; set; }
    public int Assignments { get; set; }
    public int Submissions { get; set; }
}

/// <summary>Yeni tədris ili: bütün qrupların kursu bir vahid artır (qrupun kodu və tələbələri qalır).</summary>
public class AdvanceCoursesResultDto
{
    public int Advanced { get; set; }

    /// <summary>Artıq son kursda (6-cı) olan qruplar — onlar dəyişmir, adətən məzun qrupudur.</summary>
    public List<string> AtLastCourse { get; set; } = new();
}

public class CreateFacultyRequest
{
    [Required(ErrorMessage = "Fakültənin adı vacibdir.")]
    [StringLength(150, MinimumLength = 3, ErrorMessage = "Ad 3–150 simvol olmalıdır.")]
    public string Name { get; set; } = string.Empty;
}

public class CreateGroupRequest
{
    [Required(ErrorMessage = "Qrup kodu vacibdir.")]
    [StringLength(30, ErrorMessage = "Qrup kodu ən çox 30 simvol ola bilər.")]
    public string Code { get; set; } = string.Empty;

    [Range(1, 6, ErrorMessage = "Kurs 1–6 arası olmalıdır.")]
    public int Course { get; set; } = 1;

    [Range(1, int.MaxValue, ErrorMessage = "Fakültə seçin.")]
    public int FacultyId { get; set; }
}
