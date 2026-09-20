using System.Net.Http.Headers;
using System.Net.Http.Json;
using Azmiu.Shared.Dtos;
using Azmiu.Shared.Dtos.Announcements;
using Azmiu.Shared.Seo;
using Azmiu.Web.Auth;

namespace Azmiu.Web.Services;

public class AnnouncementApiClient : ApiClientBase
{
    public AnnouncementApiClient(HttpClient http, BffTokenProvider tokens) : base(http, tokens)
    {
    }

    public async Task<PagedResult<AnnouncementDto>?> ListAsync(AnnouncementListRequest request, CancellationToken ct = default)
    {
        var query = new List<string> { $"page={request.Page}", $"pageSize={request.PageSize}" };
        if (request.Source is { } source) query.Add($"source={(int)source}");
        if (request.Category is { } category) query.Add($"category={(int)category}");
        if (request.Mine) query.Add("mine=true");
        if (request.IncludeExpired) query.Add("includeExpired=true");
        if (!string.IsNullOrWhiteSpace(request.Search)) query.Add("search=" + Uri.EscapeDataString(request.Search.Trim()));

        return await GetOrDefaultAsync<PagedResult<AnnouncementDto>>("api/announcements?" + string.Join("&", query), ct);
    }

    public Task<AnnouncementOverviewDto?> GetOverviewAsync(CancellationToken ct = default) =>
        GetOrDefaultAsync<AnnouncementOverviewDto>("api/announcements/overview", ct);

    public Task<AnnouncementDto?> GetAsync(int id, CancellationToken ct = default) =>
        GetOrDefaultAsync<AnnouncementDto>($"api/announcements/{id}", ct);

    /// <summary>Kanonik (slug-lı) ünvanla açılış — /announcements/payiz-semestrinin-cedveli.</summary>
    public Task<AnnouncementDto?> GetBySlugAsync(string slug, CancellationToken ct = default) =>
        Slugger.IsWellFormed(slug)
            ? GetOrDefaultAsync<AnnouncementDto>($"api/announcements/slug/{Uri.EscapeDataString(slug)}", ct)
            : Task.FromResult<AnnouncementDto?>(null);

    public Task<ApiResult<AnnouncementDto>> CreateAsync(CreateAnnouncementRequest request, CancellationToken ct = default) =>
        SendForResultAsync<AnnouncementDto>(HttpMethod.Post, "api/announcements", request, ct);

    public Task<ApiResult<AnnouncementDto>> UpdateAsync(int id, CreateAnnouncementRequest request, CancellationToken ct = default) =>
        SendForResultAsync<AnnouncementDto>(HttpMethod.Put, $"api/announcements/{id}", request, ct);

    public Task<ApiResult<bool>> ReportAsync(int id, CreateReportRequest request, CancellationToken ct = default) =>
        SendForResultAsync<bool>(HttpMethod.Post, $"api/announcements/{id}/report", request, ct);

    public Task<ApiResult<bool>> DeleteAsync(int id, CancellationToken ct = default) =>
        SendForResultAsync<bool>(HttpMethod.Delete, $"api/announcements/{id}", null, ct);

    public Task<ApiResult<bool>> TogglePinAsync(int id, CancellationToken ct = default) =>
        SendForResultAsync<bool>(HttpMethod.Post, $"api/announcements/{id}/pin", null, ct);

    /// <summary>Şəkil (brauzerdə artıq kiçildilmiş JPEG) API-yə multipart kimi ötürülür.</summary>
    public async Task<ApiResult<AnnouncementDto>> UploadImageAsync(int id, Stream content, string fileName, string contentType, CancellationToken ct = default)
    {
        try
        {
            using var form = new MultipartFormDataContent();
            var file = new StreamContent(content);
            file.Headers.ContentType = new MediaTypeHeaderValue(contentType);
            form.Add(file, "file", fileName);

            using var response = await SendContentAsync(HttpMethod.Put, $"api/announcements/{id}/image", form, ct);
            if (!response.IsSuccessStatusCode)
                return ApiResult<AnnouncementDto>.Fail(await ApiErrorReader.ExtractAsync(response, ct));

            return ApiResult<AnnouncementDto>.Ok((await response.Content.ReadFromJsonAsync<AnnouncementDto>(ct))!);
        }
        catch (HttpRequestException)
        {
            return ApiResult<AnnouncementDto>.Fail("Şəkil serverə göndərilmədi. Bir az sonra yenidən cəhd edin.");
        }
    }

    public Task<ApiResult<AnnouncementDto>> RemoveImageAsync(int id, CancellationToken ct = default) =>
        SendForResultAsync<AnnouncementDto>(HttpMethod.Delete, $"api/announcements/{id}/image", null, ct);

    public Task<HttpResponseMessage> OpenImageAsync(int id, CancellationToken ct = default) =>
        OpenStreamAsync($"api/announcements/{id}/image", ct);
}
