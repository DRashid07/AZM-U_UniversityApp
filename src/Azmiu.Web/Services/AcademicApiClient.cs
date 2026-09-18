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

    public Task<ApiResult<FacultyDto>> UpdateFacultyAsync(int id, CreateFacultyRequest request, CancellationToken ct = default) =>
        SendForResultAsync<FacultyDto>(HttpMethod.Put, $"api/academic/faculties/{id}", request, ct);

    public Task<ApiResult<GroupDto>> UpdateGroupAsync(int id, CreateGroupRequest request, CancellationToken ct = default) =>
        SendForResultAsync<GroupDto>(HttpMethod.Put, $"api/academic/groups/{id}", request, ct);

    public Task<ApiResult<AdvanceCoursesResultDto>> AdvanceCoursesAsync(CancellationToken ct = default) =>
        SendForResultAsync<AdvanceCoursesResultDto>(HttpMethod.Post, "api/academic/groups/advance-course", null, ct);

    public Task<ApiResult<bool>> DeleteFacultyAsync(int id, CancellationToken ct = default) =>
        SendForResultAsync<bool>(HttpMethod.Delete, $"api/academic/faculties/{id}", null, ct);

    public Task<ApiResult<GroupDto>> CreateGroupAsync(CreateGroupRequest request, CancellationToken ct = default) =>
        SendForResultAsync<GroupDto>(HttpMethod.Post, "api/academic/groups", request, ct);

    public Task<ApiResult<GroupUsageDto>> GetGroupUsageAsync(int id, CancellationToken ct = default) =>
        SendForResultAsync<GroupUsageDto>(HttpMethod.Get, $"api/academic/groups/{id}/usage", null, ct);

    public Task<ApiResult<bool>> DeleteGroupAsync(int id, CancellationToken ct = default) =>
        SendForResultAsync<bool>(HttpMethod.Delete, $"api/academic/groups/{id}", null, ct);

    public async Task<List<HolidayDto>> GetHolidaysAsync(CancellationToken ct = default) =>
        await GetOrDefaultAsync<List<HolidayDto>>("api/academic/holidays", ct) ?? new List<HolidayDto>();

    public Task<ApiResult<HolidayDto>> CreateHolidayAsync(CreateHolidayRequest request, CancellationToken ct = default) =>
        SendForResultAsync<HolidayDto>(HttpMethod.Post, "api/academic/holidays", request, ct);

    public Task<ApiResult<bool>> DeleteHolidayAsync(int id, CancellationToken ct = default) =>
        SendForResultAsync<bool>(HttpMethod.Delete, $"api/academic/holidays/{id}", null, ct);
}
