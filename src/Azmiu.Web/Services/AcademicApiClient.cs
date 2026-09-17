using Azmiu.Shared.Dtos.Academic;
using Azmiu.Shared.Dtos.Schedule;
using Azmiu.Web.Auth;

namespace Azmiu.Web.Services;

public class AcademicApiClient : ApiClientBase
{
    public AcademicApiClient(HttpClient http, BffTokenProvider tokens) : base(http, tokens)
    {
    }

    public async Task<List<FacultyDto>> GetFacultiesAsync(CancellationToken ct = default) =>
        await GetOrDefaultAsync<List<FacultyDto>>("api/academic/faculties", ct) ?? new List<FacultyDto>();

    public Task<SemesterSettingsDto?> GetSemesterAsync(CancellationToken ct = default) =>
        GetOrDefaultAsync<SemesterSettingsDto>("api/academic/semester", ct);

    public Task<ApiResult<SemesterSettingsDto>> UpdateSemesterAsync(SemesterSettingsDto settings, CancellationToken ct = default) =>
        SendForResultAsync<SemesterSettingsDto>(HttpMethod.Put, "api/academic/semester", settings, ct);

    public Task<ApiResult<FacultyDto>> CreateFacultyAsync(CreateFacultyRequest request, CancellationToken ct = default) =>
        SendForResultAsync<FacultyDto>(HttpMethod.Post, "api/academic/faculties", request, ct);

    public Task<ApiResult<bool>> DeleteFacultyAsync(int id, CancellationToken ct = default) =>
        SendForResultAsync<bool>(HttpMethod.Delete, $"api/academic/faculties/{id}", null, ct);

    public Task<ApiResult<GroupDto>> CreateGroupAsync(CreateGroupRequest request, CancellationToken ct = default) =>
        SendForResultAsync<GroupDto>(HttpMethod.Post, "api/academic/groups", request, ct);

    public Task<ApiResult<bool>> DeleteGroupAsync(int id, CancellationToken ct = default) =>
        SendForResultAsync<bool>(HttpMethod.Delete, $"api/academic/groups/{id}", null, ct);
}
