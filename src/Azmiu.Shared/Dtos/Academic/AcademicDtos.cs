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
