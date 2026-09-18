using System.Security.Claims;
using Azmiu.Shared.Dtos.Auth;
using Azmiu.Shared.Enums;
using Azmiu.Web.Auth;

namespace Azmiu.Web.Services;

/// <summary>
/// Daxil olmuş istifadəçinin öz hesabı. Cookie-dəki qrup claim-i girişdəki vəziyyətdir — admin qrupu silə bilər,
/// ona görə qrupdan asılı səhifələr (ana səhifə, cədvəl, bulud) cari qrupu buradan, API-dən oxuyur.
/// </summary>
public class AccountApiClient : ApiClientBase
{
    public AccountApiClient(HttpClient http, BffTokenProvider tokens) : base(http, tokens)
    {
    }

    public Task<UserDto?> GetMeAsync(CancellationToken ct = default) =>
        GetOrDefaultAsync<UserDto>("api/auth/me", ct);

    /// <summary>
    /// Tələbənin cari qrupu (qrupsuzdursa null). Tələbə olmayanlar üçün API-yə sorğu getmir.
    /// API əlçatmazdırsa cookie-dəki dəyər istifadə olunur — səhifə «qrupsuz» vəziyyətinə düşməsin.
    /// </summary>
    public async Task<StudentGroup?> GetStudentGroupAsync(ClaimsPrincipal user, CancellationToken ct = default)
    {
        if (!user.IsInRole("Student"))
            return null;

        var me = await GetMeAsync(ct);
        if (me is not null)
            return new StudentGroup(me.GroupId, me.GroupCode, me.Approval == AccountApproval.Pending);

        return new StudentGroup(
            int.TryParse(user.FindFirst(BffClaims.GroupId)?.Value, out var id) ? id : null,
            user.FindFirst(BffClaims.GroupCode)?.Value,
            PendingApproval: false);
    }

    public Task<ApiResult<UserDto>> ChooseGroupAsync(int groupId, CancellationToken ct = default) =>
        SendForResultAsync<UserDto>(HttpMethod.Put, "api/auth/me/group", new ChooseGroupRequest { GroupId = groupId }, ct);
}

/// <summary>
/// Tələbənin qrupu: <see cref="Id"/> null-dırsa tələbə qrupsuzdur və qrup seçməlidir. <see cref="PendingApproval"/> —
/// hesab universitet e-poçtu olmadan açılıb və tədris şöbəsinin təsdiqini gözləyir.
/// </summary>
public sealed record StudentGroup(int? Id, string? Code, bool PendingApproval)
{
    public bool IsMissing => Id is null;
}
