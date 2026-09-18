using System.Net.Http.Headers;
using System.Net.Http.Json;
using Azmiu.Shared.Dtos.Cloud;
using Azmiu.Web.Auth;

namespace Azmiu.Web.Services;

public class CloudApiClient : ApiClientBase
{
    public CloudApiClient(HttpClient http, BffTokenProvider tokens) : base(http, tokens)
    {
    }

    public async Task<List<CourseDto>> GetCoursesAsync(CancellationToken ct = default) =>
        await GetOrDefaultAsync<List<CourseDto>>("api/cloud/courses", ct) ?? new List<CourseDto>();

    public Task<CourseDetailDto?> GetCourseAsync(int courseId, CancellationToken ct = default) =>
        GetOrDefaultAsync<CourseDetailDto>($"api/cloud/courses/{courseId}", ct);

    public Task<ApiResult<CourseDto>> CreateCourseAsync(CreateCourseRequest request, CancellationToken ct = default) =>
        SendForResultAsync<CourseDto>(HttpMethod.Post, "api/cloud/courses", request, ct);

    public Task<ApiResult<CourseDto>> UpdateCourseAsync(int courseId, UpdateCourseRequest request, CancellationToken ct = default) =>
        SendForResultAsync<CourseDto>(HttpMethod.Put, $"api/cloud/courses/{courseId}", request, ct);

    public Task<ApiResult<MaterialDto>> UpdateMaterialAsync(int materialId, UpdateMaterialRequest request, CancellationToken ct = default) =>
        SendForResultAsync<MaterialDto>(HttpMethod.Put, $"api/cloud/materials/{materialId}", request, ct);

    /// <summary>Başlıq, izah və son tarix — son tarixin uzadılması da buradandır.</summary>
    public Task<ApiResult<AssignmentDto>> UpdateAssignmentAsync(int assignmentId, CreateAssignmentRequest request, CancellationToken ct = default) =>
        SendForResultAsync<AssignmentDto>(HttpMethod.Put, $"api/cloud/assignments/{assignmentId}", request, ct);

    public Task<ApiResult<bool>> DeleteCourseAsync(int courseId, CancellationToken ct = default) =>
        SendForResultAsync<bool>(HttpMethod.Delete, $"api/cloud/courses/{courseId}", null, ct);

    public Task<ApiResult<MaterialDto>> UploadMaterialAsync(int courseId, string? title, Stream content, string fileName, CancellationToken ct = default) =>
        UploadAsync<MaterialDto>($"api/cloud/courses/{courseId}/materials", content, fileName,
            ("title", title ?? string.Empty), ct);

    public Task<ApiResult<bool>> DeleteMaterialAsync(int materialId, CancellationToken ct = default) =>
        SendForResultAsync<bool>(HttpMethod.Delete, $"api/cloud/materials/{materialId}", null, ct);

    public Task<ApiResult<AssignmentDto>> CreateAssignmentAsync(int courseId, CreateAssignmentRequest request, CancellationToken ct = default) =>
        SendForResultAsync<AssignmentDto>(HttpMethod.Post, $"api/cloud/courses/{courseId}/assignments", request, ct);

    public Task<ApiResult<bool>> DeleteAssignmentAsync(int assignmentId, CancellationToken ct = default) =>
        SendForResultAsync<bool>(HttpMethod.Delete, $"api/cloud/assignments/{assignmentId}", null, ct);

    public async Task<List<SubmissionDto>> GetSubmissionsAsync(int assignmentId, CancellationToken ct = default) =>
        await GetOrDefaultAsync<List<SubmissionDto>>($"api/cloud/assignments/{assignmentId}/submissions", ct)
        ?? new List<SubmissionDto>();

    public Task<ApiResult<SubmissionDto>> SubmitAsync(int assignmentId, string? note, Stream content, string fileName, CancellationToken ct = default) =>
        UploadAsync<SubmissionDto>($"api/cloud/assignments/{assignmentId}/submissions", content, fileName,
            ("note", note ?? string.Empty), ct);

    public Task<ApiResult<bool>> WithdrawSubmissionAsync(int submissionId, CancellationToken ct = default) =>
        SendForResultAsync<bool>(HttpMethod.Delete, $"api/cloud/submissions/{submissionId}", null, ct);

    public Task<ApiResult<SubmissionDto>> ReviewSubmissionAsync(int submissionId, ReviewSubmissionRequest request, CancellationToken ct = default) =>
        SendForResultAsync<SubmissionDto>(HttpMethod.Post, $"api/cloud/submissions/{submissionId}/review", request, ct);

    /// <summary>Endirmə üçün API cavabı olduğu kimi (axınla) qaytarılır — Web onu brauzerə ötürür.</summary>
    public Task<HttpResponseMessage> OpenMaterialAsync(int materialId, CancellationToken ct = default) =>
        OpenStreamAsync($"api/cloud/materials/{materialId}/file", ct);

    public Task<HttpResponseMessage> OpenSubmissionAsync(int submissionId, CancellationToken ct = default) =>
        OpenStreamAsync($"api/cloud/submissions/{submissionId}/file", ct);

    private async Task<ApiResult<T>> UploadAsync<T>(string url, Stream content, string fileName, (string Name, string Value) field, CancellationToken ct)
    {
        try
        {
            using var form = new MultipartFormDataContent();
            var file = new StreamContent(content);
            file.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
            form.Add(file, "file", fileName);
            form.Add(new StringContent(field.Value), field.Name);

            using var response = await SendContentAsync(HttpMethod.Post, url, form, ct);
            if (!response.IsSuccessStatusCode)
                return ApiResult<T>.Fail(await ApiErrorReader.ExtractAsync(response, ct));

            var value = await response.Content.ReadFromJsonAsync<T>(ct);
            return ApiResult<T>.Ok(value!);
        }
        catch (HttpRequestException)
        {
            return ApiResult<T>.Fail("Fayl serverə göndərilmədi. Bir az sonra yenidən cəhd edin.");
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            // HttpClient-in vaxt limiti də bu tipdə gəlir; tutulmasa Blazor dövrəsi çökür və səhifə yenidən qoşulur.
            return ApiResult<T>.Fail("Fayl gözlənilən müddətdə yüklənmədi. İnternet bağlantınızı yoxlayıb yenidən cəhd edin.");
        }
    }
}
