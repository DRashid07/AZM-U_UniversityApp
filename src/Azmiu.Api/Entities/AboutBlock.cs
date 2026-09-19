using System.ComponentModel.DataAnnotations;

namespace Azmiu.Api.Entities;

/// <summary>«Haqqımızda» bölməsinin kiçik məlumat bloku (məs. «Cədvəli kim daxil edir?»).</summary>
public class AboutBlock : ISiteContentItem
{
    public int Id { get; set; }

    [Required]
    [MaxLength(80)]
    public string Title { get; set; } = string.Empty;

    [Required]
    [MaxLength(500)]
    public string Text { get; set; } = string.Empty;

    [Required]
    [MaxLength(60)]
    public string Icon { get; set; } = string.Empty;

    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
}
