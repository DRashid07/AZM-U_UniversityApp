using System.ComponentModel.DataAnnotations;

namespace Azmiu.Shared.Dtos.Admin;

public class TeacherDto
{
    public Guid Id { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public int CourseCount { get; set; }
    public DateTime CreatedAt { get; set; }

    /// <summary>Müəllim hələ şifrə təyin etməyibsə hesab dəvət mərhələsindədir.</summary>
    public bool HasPassword { get; set; }
}

public class CreateTeacherRequest
{
    [Required(ErrorMessage = "Ad və soyad vacibdir.")]
    [StringLength(100, MinimumLength = 3, ErrorMessage = "Ad ən azı 3 simvol olmalıdır.")]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "E-poçt vacibdir.")]
    [EmailAddress(ErrorMessage = "Düzgün e-poçt daxil edin.")]
    [StringLength(254, ErrorMessage = "E-poçt çox uzundur.")]
    public string Email { get; set; } = string.Empty;
}
