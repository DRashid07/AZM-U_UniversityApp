using System.ComponentModel.DataAnnotations;

namespace Azmiu.Api.Entities;

/// <summary>
/// Dərs keçirilməyən gün(lər): dövlət bayramı, köçürülmüş qeyri-iş günü, qısa tətil. Tarixləri hər il
/// admin daxil edir — dini bayramların və köçürmələrin tarixi Nazirlər Kabinetinin qərarı ilə dəyişir.
/// </summary>
public class Holiday
{
    public int Id { get; set; }

    [Required]
    [MaxLength(100)]
    public string Name { get; set; } = string.Empty;

    public DateOnly StartDate { get; set; }

    /// <summary>Son gün (daxil); bir günlük bayramda <see cref="StartDate"/> ilə eynidir.</summary>
    public DateOnly EndDate { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
