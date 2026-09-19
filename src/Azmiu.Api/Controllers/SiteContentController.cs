using Azmiu.Api.Auth;
using Azmiu.Api.Common;
using Azmiu.Api.Hosting;
using Azmiu.Api.SiteContent;
using Azmiu.Shared.Dtos.SiteContent;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OutputCaching;

namespace Azmiu.Api.Controllers;

/// <summary>
/// Ana səhifənin məzmunu (V7 SiteContentController kimi): oxu hamı üçündür və keşlənir, dəyişiklik yalnız admin üçündür.
/// Hər dəyişiklikdən sonra keş teqi silinir — qonaq yeni mətni dərhal görür.
/// </summary>
[ApiController]
[Route("api/site-content")]
[Authorize(Roles = Roles.Admin)]
public class SiteContentController : ControllerBase
{
    private readonly ISiteContentService _content;
    private readonly IOutputCacheStore _cache;

    public SiteContentController(ISiteContentService content, IOutputCacheStore cache)
    {
        _content = content;
        _cache = cache;
    }

    [AllowAnonymous]
    [HttpGet("home")]
    [OutputCache(PolicyName = OutputCachePolicies.SiteContent)]
    public async Task<ActionResult<HomeContentDto>> Home(CancellationToken ct) =>
        Ok(await _content.GetHomeAsync(ct));

    [HttpGet]
    public async Task<ActionResult<SiteContentAdminDto>> Get(CancellationToken ct) =>
        Ok(await _content.GetAdminAsync(ct));

    [HttpPut("texts")]
    public async Task<ActionResult> SaveTexts(SiteTextsDto dto, CancellationToken ct)
    {
        await _content.SaveTextsAsync(dto, ct);
        await EvictAsync(ct);
        return Ok(true);
    }

    [HttpPost("services")]
    public Task<ActionResult> CreateService(ServiceCardDto dto, CancellationToken ct) =>
        SavedAsync(_content.SaveServiceAsync(WithId(dto, 0), ct), ct);

    [HttpPut("services/{id:int:min(1)}")]
    public Task<ActionResult> UpdateService(int id, ServiceCardDto dto, CancellationToken ct) =>
        SavedAsync(_content.SaveServiceAsync(WithId(dto, id), ct), ct);

    [HttpDelete("services/{id:int:min(1)}")]
    public Task<ActionResult> DeleteService(int id, CancellationToken ct) =>
        SavedAsync(_content.DeleteServiceAsync(id, ct), ct);

    [HttpPost("about")]
    public Task<ActionResult> CreateAbout(AboutBlockDto dto, CancellationToken ct) =>
        SavedAsync(_content.SaveAboutAsync(WithId(dto, 0), ct), ct);

    [HttpPut("about/{id:int:min(1)}")]
    public Task<ActionResult> UpdateAbout(int id, AboutBlockDto dto, CancellationToken ct) =>
        SavedAsync(_content.SaveAboutAsync(WithId(dto, id), ct), ct);

    [HttpDelete("about/{id:int:min(1)}")]
    public Task<ActionResult> DeleteAbout(int id, CancellationToken ct) =>
        SavedAsync(_content.DeleteAboutAsync(id, ct), ct);

    [HttpPost("testimonials")]
    public Task<ActionResult> CreateTestimonial(TestimonialDto dto, CancellationToken ct) =>
        SavedAsync(_content.SaveTestimonialAsync(WithId(dto, 0), ct), ct);

    [HttpPut("testimonials/{id:int:min(1)}")]
    public Task<ActionResult> UpdateTestimonial(int id, TestimonialDto dto, CancellationToken ct) =>
        SavedAsync(_content.SaveTestimonialAsync(WithId(dto, id), ct), ct);

    [HttpDelete("testimonials/{id:int:min(1)}")]
    public Task<ActionResult> DeleteTestimonial(int id, CancellationToken ct) =>
        SavedAsync(_content.DeleteTestimonialAsync(id, ct), ct);

    [HttpPost("faq")]
    public Task<ActionResult> CreateFaq(FaqItemDto dto, CancellationToken ct) =>
        SavedAsync(_content.SaveFaqAsync(WithId(dto, 0), ct), ct);

    [HttpPut("faq/{id:int:min(1)}")]
    public Task<ActionResult> UpdateFaq(int id, FaqItemDto dto, CancellationToken ct) =>
        SavedAsync(_content.SaveFaqAsync(WithId(dto, id), ct), ct);

    [HttpDelete("faq/{id:int:min(1)}")]
    public Task<ActionResult> DeleteFaq(int id, CancellationToken ct) =>
        SavedAsync(_content.DeleteFaqAsync(id, ct), ct);

    private async Task<ActionResult> SavedAsync<T>(Task<ServiceResult<T>> operation, CancellationToken ct)
    {
        var result = await operation;
        if (result.Succeeded)
            await EvictAsync(ct);
        return result.ToActionResult(this);
    }

    private ValueTask EvictAsync(CancellationToken ct) => _cache.EvictByTagAsync(OutputCachePolicies.SiteContent, ct);

    // Id marşrutdan gəlir: POST həmişə yeni element yaradır, PUT gövdədəki id-yə baxmır.
    private static ServiceCardDto WithId(ServiceCardDto dto, int id) { dto.Id = id; return dto; }
    private static AboutBlockDto WithId(AboutBlockDto dto, int id) { dto.Id = id; return dto; }
    private static TestimonialDto WithId(TestimonialDto dto, int id) { dto.Id = id; return dto; }
    private static FaqItemDto WithId(FaqItemDto dto, int id) { dto.Id = id; return dto; }
}
