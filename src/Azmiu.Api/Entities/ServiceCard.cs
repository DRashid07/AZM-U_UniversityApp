using System.ComponentModel.DataAnnotations;
using Azmiu.Shared.Enums;

namespace Azmiu.Api.Entities;

/// <summary>Ana səhifənin «Xidmətlər» bölməsindəki böyük kart (UniAz «Xidmətlərimiz» kimi yapışqan yığın).</summary>
public class ServiceCard : ISiteContentItem
{
    public int Id { get; set; }

    [Required]
    [MaxLength(30)]
    public string Label { get; set; } = string.Empty;

    [Required]
    [MaxLength(90)]
    public string Title { get; set; } = string.Empty;

    [Required]
    [MaxLength(400)]
    public string Text { get; set; } = string.Empty;

    [MaxLength(200)]
    public string? Points { get; set; }

    [Required]
    [MaxLength(40)]
    public string ButtonLabel { get; set; } = string.Empty;

    [Required]
    [MaxLength(300)]
    public string LinkUrl { get; set; } = string.Empty;

    [Required]
    [MaxLength(60)]
    public string Icon { get; set; } = string.Empty;

    public SiteTone Tone { get; set; }
    public ServiceVisual Visual { get; set; }
    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
}
