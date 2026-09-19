using System.ComponentModel.DataAnnotations;

namespace Azmiu.Api.Entities;

/// <summary>Ana səhifənin FAQ bölməsindəki sual (/faq səhifəsi ayrıdır — orada linkli ətraflı cavablar var).</summary>
public class FaqItem : ISiteContentItem
{
    public int Id { get; set; }

    [Required]
    [MaxLength(200)]
    public string Question { get; set; } = string.Empty;

    [Required]
    [MaxLength(1000)]
    public string Answer { get; set; } = string.Empty;

    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
}
