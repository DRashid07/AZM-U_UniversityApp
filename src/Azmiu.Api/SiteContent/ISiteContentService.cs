using Azmiu.Api.Common;
using Azmiu.Shared.Dtos.SiteContent;

namespace Azmiu.Api.SiteContent;

/// <summary>Ana səhifənin admin paneldən dəyişən məzmunu (V7 ISiteContentService kimi).</summary>
public interface ISiteContentService
{
    /// <summary>Qonağın gördüyü: yalnız aktiv elementlər, sırası ilə, üstəgəl bazadan sayılan rəqəmlər.</summary>
    Task<HomeContentDto> GetHomeAsync(CancellationToken ct = default);

    /// <summary>Admin paneli: gizlədilmiş elementlər də.</summary>
    Task<SiteContentAdminDto> GetAdminAsync(CancellationToken ct = default);

    Task SaveTextsAsync(SiteTextsDto dto, CancellationToken ct = default);

    Task<ServiceResult<ServiceCardDto>> SaveServiceAsync(ServiceCardDto dto, CancellationToken ct = default);
    Task<ServiceResult<bool>> DeleteServiceAsync(int id, CancellationToken ct = default);

    Task<ServiceResult<AboutBlockDto>> SaveAboutAsync(AboutBlockDto dto, CancellationToken ct = default);
    Task<ServiceResult<bool>> DeleteAboutAsync(int id, CancellationToken ct = default);

    Task<ServiceResult<TestimonialDto>> SaveTestimonialAsync(TestimonialDto dto, CancellationToken ct = default);
    Task<ServiceResult<bool>> DeleteTestimonialAsync(int id, CancellationToken ct = default);

    Task<ServiceResult<FaqItemDto>> SaveFaqAsync(FaqItemDto dto, CancellationToken ct = default);
    Task<ServiceResult<bool>> DeleteFaqAsync(int id, CancellationToken ct = default);
}
