using System.ComponentModel.DataAnnotations;

namespace Azmiu.Api.Entities;

/// <summary>Ana səhifədəki rəy. Əvvəlcədən doldurulmur — yalnız admin real rəy əlavə edəndə bölmə görünür.</summary>
public class Testimonial : ISiteContentItem
{
    public int Id { get; set; }

    [Required]
    [MaxLength(100)]
    public string AuthorName { get; set; } = string.Empty;

    [MaxLength(100)]
    public string? Role { get; set; }

    [Required]
    [MaxLength(500)]
    public string Text { get; set; } = string.Empty;

    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
}
