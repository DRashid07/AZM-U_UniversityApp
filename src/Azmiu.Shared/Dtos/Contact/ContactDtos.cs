using System.ComponentModel.DataAnnotations;
using Azmiu.Shared.Enums;

namespace Azmiu.Shared.Dtos.Contact;

public class CreateContactMessageRequest
{
    [Required(ErrorMessage = "Adınızı yazın.")]
    [StringLength(100, MinimumLength = 2, ErrorMessage = "Ad 2–100 simvol olmalıdır.")]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "E-poçt vacibdir — cavab ora göndəriləcək.")]
    [EmailAddress(ErrorMessage = "Düzgün e-poçt daxil edin.")]
    [StringLength(254, ErrorMessage = "E-poçt çox uzundur.")]
    public string Email { get; set; } = string.Empty;

    public ContactTopic Topic { get; set; } = ContactTopic.Portal;

    [Required(ErrorMessage = "Mövzunu yazın.")]
    [StringLength(150, MinimumLength = 3, ErrorMessage = "Mövzu 3–150 simvol olmalıdır.")]
    public string Subject { get; set; } = string.Empty;

    [Required(ErrorMessage = "Mesajı yazın.")]
    [StringLength(2000, MinimumLength = 10, ErrorMessage = "Mesaj 10–2000 simvol olmalıdır.")]
    public string Body { get; set; } = string.Empty;
}

public class ContactMessageDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public ContactTopic Topic { get; set; }
    public string Subject { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;

    /// <summary>Müraciət daxil olmuş hesabdan gəlibsə — admin istifadəçini tanıyır (qrupu ilə).</summary>
    public bool FromAccount { get; set; }
    public string? GroupCode { get; set; }

    public ContactStatus Status { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? HandledAt { get; set; }
}
