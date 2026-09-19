using System.Security.Claims;
using Azmiu.Api.Auth;
using Azmiu.Api.Common;
using Azmiu.Api.Contact;
using Azmiu.Shared.Dtos;
using Azmiu.Shared.Dtos.Contact;
using Azmiu.Shared.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Azmiu.Api.Controllers;

/// <summary>Əlaqə forması: müraciəti hər kəs göndərir (daxil olmadan da), siyahını yalnız admin görür.</summary>
[ApiController]
[Route("api/contact")]
public class ContactController : ControllerBase
{
    private readonly IContactService _contact;

    public ContactController(IContactService contact) => _contact = contact;

    [EnableRateLimiting("contact")]
    [HttpPost]
    public async Task<ActionResult> Send(CreateContactMessageRequest request, CancellationToken ct)
    {
        Guid? userId = Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;
        return (await _contact.CreateAsync(request, userId, ct)).ToActionResult(this);
    }

    [Authorize(Roles = Roles.Admin)]
    [HttpGet]
    public async Task<ActionResult<PagedResult<ContactMessageDto>>> List(
        [FromQuery] ContactStatus? status, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default) =>
        Ok(await _contact.ListAsync(status, page, pageSize, ct));

    [Authorize(Roles = Roles.Admin)]
    [HttpPost("{id:int}/handled")]
    public async Task<ActionResult> MarkHandled(int id, CancellationToken ct) =>
        (await _contact.MarkHandledAsync(id, ct)).ToActionResult(this);

    [Authorize(Roles = Roles.Admin)]
    [HttpDelete("{id:int}")]
    public async Task<ActionResult> Delete(int id, CancellationToken ct) =>
        (await _contact.DeleteAsync(id, ct)).ToActionResult(this);
}
