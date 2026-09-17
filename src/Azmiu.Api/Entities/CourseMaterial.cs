using System.ComponentModel.DataAnnotations;

namespace Azmiu.Api.Entities;

/// <summary>Müəllimin fənnə yüklədiyi PDF material. Fayl özü bazada deyil, fayl anbarındadır.</summary>
public class CourseMaterial
{
    public int Id { get; set; }

    public int CourseId { get; set; }
    public Course? Course { get; set; }

    [Required]
    [MaxLength(150)]
    public string Title { get; set; } = string.Empty;

    /// <summary>Anbardakı yol — <c>courses/{courseId}/materials/{guid}.pdf</c>.</summary>
    [Required]
    [MaxLength(300)]
    public string StoragePath { get; set; } = string.Empty;

    /// <summary>İstifadəçinin yüklədiyi faylın adı — yükləmə zamanı brauzerə bu adla verilir.</summary>
    [Required]
    [MaxLength(200)]
    public string FileName { get; set; } = string.Empty;

    [MaxLength(120)]
    public string ContentType { get; set; } = string.Empty;

    public long SizeBytes { get; set; }

    public Guid UploadedById { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
