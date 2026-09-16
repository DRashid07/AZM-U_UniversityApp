using System.ComponentModel.DataAnnotations;

namespace Azmiu.Api.Entities;

/// <summary>
/// Bazada saxlanılan arxa plan işi (məktub, qeydiyyatın tamamlanması, sıfırlama kodu).
/// API restart olsa da itmir; uğursuz iş artan fasilələrlə yenidən cəhd edilir.
/// </summary>
public class OutboxMessage
{
    public long Id { get; set; }

    [Required]
    [MaxLength(40)]
    public string Type { get; set; } = string.Empty;

    /// <summary>Loglar və monitorinq üçün qısa ad (məs. "EmailConfirmation"). Şəxsi məlumat yazılmır.</summary>
    [MaxLength(60)]
    public string Purpose { get; set; } = string.Empty;

    /// <summary>Data Protection ilə şifrələnmiş JSON. İş bitəndə (və ya imtina ediləndə) silinir.</summary>
    public string Payload { get; set; } = string.Empty;

    public int Attempts { get; set; }

    public DateTime NextAttemptAt { get; set; } = DateTime.UtcNow;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? ProcessedAt { get; set; }

    public bool Abandoned { get; set; }

    [MaxLength(500)]
    public string? LastError { get; set; }

    /// <summary>İşi götürən instansiya bu vaxta qədər ona sahibdir; proses çöksə, vaxt bitəndən sonra iş yenidən götürülür.</summary>
    public DateTime? LockedUntil { get; set; }

    /// <summary>Eyni işi iki instansiyanın eyni anda götürməsinin qarşısını alır.</summary>
    [ConcurrencyCheck]
    public Guid Version { get; set; } = Guid.NewGuid();
}
