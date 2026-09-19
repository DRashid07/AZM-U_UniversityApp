using Azmiu.Shared.Dtos.Contact;
using Azmiu.Shared.Enums;
using Azmiu.Web.Security;
using Azmiu.Web.Services;
using Microsoft.AspNetCore.Antiforgery;

namespace Azmiu.Web.Endpoints;

/// <summary>
/// Əlaqə forması adi HTML form POST-dur (JavaScript-siz də işləyir). Qeydiyyat forması kimi qorunur:
/// antiforgery, honeypot, forma açılandan göndərilənə qədər minimum vaxt və IP üzrə limit.
/// </summary>
public static class ContactEndpoints
{
    private const int MinFormFillSeconds = 3;

    public static void MapContactEndpoints(this WebApplication app)
    {
        app.MapPost("/contact/send", async (HttpContext ctx, ContactApiClient contact, IAntiforgery antiforgery, FormTimestamp formTimestamp) =>
        {
            try
            {
                await antiforgery.ValidateRequestAsync(ctx);
            }
            catch (AntiforgeryValidationException)
            {
                return Results.LocalRedirect("/contact?error=" + Enc("Sessiya etibarsızdır. Səhifəni yeniləyib yenidən göndərin."));
            }

            var form = await ctx.Request.ReadFormAsync();
            var request = new CreateContactMessageRequest
            {
                Name = form["name"].ToString().Trim(),
                Email = form["email"].ToString().Trim(),
                Topic = Enum.TryParse<ContactTopic>(form["topic"], out var topic) && Enum.IsDefined(topic) ? topic : ContactTopic.Other,
                Subject = form["subject"].ToString().Trim(),
                Body = form["message"].ToString().Trim()
            };

            // Mesaj mətni ünvana yazılmır (uzun ola bilər) — xəta olanda qısa sahələr geri qaytarılır.
            var back = $"&name={Enc(request.Name)}&email={Enc(request.Email)}&topic={request.Topic}&subject={Enc(request.Subject)}";

            // Honeypot doludursa bot uğur görür, amma heç nə göndərilmir.
            if (!string.IsNullOrEmpty(form["website"].ToString()))
                return Results.LocalRedirect("/contact?sent=1");

            if (formTimestamp.Elapsed(form["form_loaded_at"].ToString()) is not { } elapsed)
                return Results.LocalRedirect("/contact?error=" + Enc("Forma sessiyası tapılmadı. Səhifəni yeniləyib yenidən göndərin.") + back);
            if (elapsed < TimeSpan.FromSeconds(MinFormFillSeconds))
                return Results.LocalRedirect("/contact?error=" + Enc("Forma çox tez göndərildi. Bir az gözləyib yenidən cəhd edin.") + back);

            if (Validate(request) is { } validationError)
                return Results.LocalRedirect("/contact?error=" + Enc(validationError) + back);

            var result = await contact.SendAsync(request);
            return result.Succeeded
                ? Results.LocalRedirect("/contact?sent=1")
                : Results.LocalRedirect("/contact?error=" + Enc(result.Error ?? "Müraciət göndərilmədi.") + back);
        }).RequireRateLimiting("contact").DisableAntiforgery();
    }

    private static string? Validate(object request)
    {
        var context = new System.ComponentModel.DataAnnotations.ValidationContext(request);
        var results = new List<System.ComponentModel.DataAnnotations.ValidationResult>();
        return System.ComponentModel.DataAnnotations.Validator.TryValidateObject(request, context, results, validateAllProperties: true)
            ? null
            : string.Join(" ", results.Select(r => r.ErrorMessage));
    }

    private static string Enc(string value) => Uri.EscapeDataString(value);
}
