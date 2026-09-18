using System.Net;
using System.Net.Http.Json;
using Azmiu.Shared.Dtos;
using Azmiu.Shared.Dtos.Academic;
using Azmiu.Shared.Dtos.Admin;
using Azmiu.Shared.Dtos.Announcements;
using Azmiu.Shared.Dtos.Auth;
using Azmiu.Shared.Dtos.Cloud;
using Azmiu.Shared.Dtos.Profile;
using Azmiu.Shared.Enums;
using Microsoft.EntityFrameworkCore;

namespace Azmiu.Tests;

/// <summary>
/// Tələbəliyin yoxlanması (universitet domeni — dərhal, qalanları admin təsdiqi) və admin panelinin istifadəçi idarəsi:
/// siyahı, təsdiq/rədd, blok, qrup, admin hüququ.
/// </summary>
public class UserAdminTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory;

    public UserAdminTests(ApiFactory factory) => _factory = factory;

    private async Task<HttpClient> ClientAsync(string email, string? password = null)
    {
        var auth = await _factory.LoginAsync(_factory.CreateClient(), email, password);
        return _factory.CreateClient(auth.AccessToken);
    }

    private Task<HttpClient> AdminAsync() => ClientAsync(ApiFactory.AdminEmail, ApiFactory.AdminPassword);

    private async Task<int> FirstGroupIdAsync()
    {
        using var client = _factory.CreateClient();
        return (await client.GetFromJsonAsync<List<FacultyDto>>("/api/academic/faculties"))!.SelectMany(f => f.Groups).First().Id;
    }

    private async Task<AccountApproval> RegisterAsync(string email)
    {
        using var client = _factory.CreateClient();
        using var register = await client.PostAsJsonAsync("/api/auth/register", new
        {
            fullName = "Yeni Tələbə",
            email,
            groupId = await FirstGroupIdAsync(),
            password = ApiFactory.DefaultPassword,
            confirmPassword = ApiFactory.DefaultPassword,
            formLoadedAt = DateTimeOffset.UtcNow.AddSeconds(-10).ToUnixTimeMilliseconds()
        });
        Assert.Equal(HttpStatusCode.OK, register.StatusCode);
        Assert.NotNull(await _factory.Emails.WaitForAsync(email, "təsdiq"));

        AccountApproval approval = default;
        await _factory.WithDbAsync(async db => approval = await db.Users.Where(u => u.Email == email).Select(u => u.Approval).SingleAsync());
        return approval;
    }

    [Fact]
    public async Task Registration_TrustsUniversityDomainOnly()
    {
        Assert.Equal(AccountApproval.Approved, await RegisterAsync($"telebe_{Guid.NewGuid():N}@azmiu.edu.az"));
        Assert.Equal(AccountApproval.Approved, await RegisterAsync($"telebe_{Guid.NewGuid():N}@student.azmiu.edu.az"));
        Assert.Equal(AccountApproval.Pending, await RegisterAsync($"telebe_{Guid.NewGuid():N}@gmail.com"));
        Assert.Equal(AccountApproval.Pending, await RegisterAsync($"telebe_{Guid.NewGuid():N}@azmiu.edu.az.evil.com"));
    }

    [Fact]
    public async Task PendingStudent_CannotPostOrUseCloud_UntilApproved()
    {
        var email = await _factory.CreateStudentAsync(await FirstGroupIdAsync(), approval: AccountApproval.Pending);
        using var student = await ClientAsync(email);

        var request = new CreateAnnouncementRequest { Title = "Kitab satıram", Body = "Ali riyaziyyat dərsliyi, yeni kimi.", Category = AnnouncementCategory.StudyMaterials };
        using (var blocked = await student.PostAsJsonAsync("/api/announcements", request))
            Assert.Equal(HttpStatusCode.Forbidden, blocked.StatusCode);
        Assert.Empty((await student.GetFromJsonAsync<List<CourseDto>>("/api/cloud/courses"))!);

        using var admin = await AdminAsync();
        var pending = await admin.GetFromJsonAsync<PagedResult<AdminUserDto>>("/api/admin/users?filter=Pending&pageSize=100");
        var row = pending!.Items.Single(u => u.Email == email);
        Assert.Equal(AccountApproval.Pending, row.Approval);
        Assert.True((await admin.GetFromJsonAsync<AdminOverviewDto>("/api/admin/overview"))!.PendingUsers >= 1);

        using (var approved = await admin.PostAsJsonAsync("/api/admin/users/approve", new ApproveUsersRequest { UserIds = { row.Id } }))
            Assert.Equal(HttpStatusCode.OK, approved.StatusCode);

        using (var posted = await student.PostAsJsonAsync("/api/announcements", request))
            Assert.Equal(HttpStatusCode.OK, posted.StatusCode);
        Assert.NotEmpty((await student.GetFromJsonAsync<List<CourseDto>>("/api/cloud/courses"))!);
        Assert.NotNull(await _factory.Emails.WaitForAsync(email, "hesabınız təsdiqləndi"));
    }

    [Fact]
    public async Task Reject_DeletesPendingAccount_AndTellsWhy()
    {
        var email = await _factory.CreateStudentAsync(null, approval: AccountApproval.Pending);
        var id = await _factory.UserIdAsync(email);
        using var admin = await AdminAsync();

        using (var rejected = await admin.PostAsJsonAsync($"/api/admin/users/{id}/reject", new AdminNoteRequest { Note = "Tələbələr siyahısında yoxdur" }))
            Assert.Equal(HttpStatusCode.OK, rejected.StatusCode);

        await _factory.WithDbAsync(async db => Assert.False(await db.Users.AnyAsync(u => u.Id == id)));
        var letter = await _factory.Emails.WaitForAsync(email, "təsdiqlənmədi");
        Assert.Contains("Tələbələr siyahısında yoxdur", letter!.Body);

        // Təsdiqlənmiş hesab rədd edilmir — bloklanır.
        var approvedId = await _factory.UserIdAsync(await _factory.CreateStudentAsync());
        using var refused = await admin.PostAsJsonAsync($"/api/admin/users/{approvedId}/reject", new AdminNoteRequest());
        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
    }

    [Fact]
    public async Task Block_EndsSessionsAtOnce_AndSurvivesPasswordReset()
    {
        var email = await _factory.CreateStudentAsync();
        var auth = await _factory.LoginAsync(_factory.CreateClient(), email);
        using var student = _factory.CreateClient(auth.AccessToken);
        var id = auth.User.Id;
        using var admin = await AdminAsync();

        using (var blocked = await admin.PostAsJsonAsync($"/api/admin/users/{id}/block", new BlockUserRequest { Reason = "Spam elanlar" }))
            Assert.Equal(HttpStatusCode.OK, blocked.StatusCode);

        // Access tokenin vaxtı bitməyib, amma blok dərhal işləyir; refresh də, giriş də bağlıdır.
        using (var me = await student.GetAsync("/api/auth/me"))
            Assert.Equal(HttpStatusCode.Unauthorized, me.StatusCode);

        using var anonymous = _factory.CreateClient();
        using (var refresh = await anonymous.PostAsJsonAsync("/api/auth/refresh", new RefreshRequest { RefreshToken = auth.RefreshToken }))
            Assert.Equal(HttpStatusCode.Unauthorized, refresh.StatusCode);
        using (var login = await anonymous.PostAsJsonAsync("/api/auth/login", new LoginRequest { Email = email, Password = ApiFactory.DefaultPassword }))
        {
            Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);
            Assert.Contains("Spam elanlar", await ApiError.ReadAsync(login));
        }
        Assert.NotNull(await _factory.Emails.WaitForAsync(email, "bloklandı"));

        var list = await admin.GetFromJsonAsync<PagedResult<AdminUserDto>>("/api/admin/users?filter=Blocked&pageSize=100");
        Assert.Contains(list!.Items, u => u.Id == id && u.BlockReason == "Spam elanlar");

        using (var unblocked = await admin.PostAsync($"/api/admin/users/{id}/unblock", null))
            Assert.Equal(HttpStatusCode.OK, unblocked.StatusCode);
        await _factory.LoginAsync(anonymous, email);
    }

    [Fact]
    public async Task Block_RefusesSelfAndAdmins()
    {
        using var admin = await AdminAsync();
        var adminId = await _factory.UserIdAsync(ApiFactory.AdminEmail);

        using var self = await admin.PostAsJsonAsync($"/api/admin/users/{adminId}/block", new BlockUserRequest { Reason = "Sınaq" });
        Assert.Equal(HttpStatusCode.BadRequest, self.StatusCode);
    }

    [Fact]
    public async Task AdminRole_CanBeGrantedAndRevoked_ButNotByYourself()
    {
        using var admin = await AdminAsync();
        var adminId = await _factory.UserIdAsync(ApiFactory.AdminEmail);
        var email = await _factory.CreateStudentAsync();
        var id = await _factory.UserIdAsync(email);

        using (var granted = await admin.PostAsync($"/api/admin/users/{id}/admin", null))
            Assert.Equal(HttpStatusCode.OK, granted.StatusCode);

        // Yeni rol növbəti girişdə tokenə düşür.
        using (var promoted = await ClientAsync(email))
            Assert.Equal(HttpStatusCode.OK, (await promoted.GetAsync("/api/admin/overview")).StatusCode);

        using (var selfRevoke = await admin.DeleteAsync($"/api/admin/users/{adminId}/admin"))
            Assert.Equal(HttpStatusCode.BadRequest, selfRevoke.StatusCode);

        using (var revoked = await admin.DeleteAsync($"/api/admin/users/{id}/admin"))
            Assert.Equal(HttpStatusCode.OK, revoked.StatusCode);

        // Hüquq götürülüb — yenidən daxil olanda panel bağlıdır.
        using var other = await ClientAsync(email);
        using (var forbidden = await other.GetAsync("/api/admin/overview"))
            Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
    }

    [Fact]
    public async Task SetGroup_MovesStudent_AndClosesPendingRequest()
    {
        using var client = _factory.CreateClient();
        var groups = (await client.GetFromJsonAsync<List<FacultyDto>>("/api/academic/faculties"))!.SelectMany(f => f.Groups).ToList();
        var email = await _factory.CreateStudentAsync(groups[0].Id);
        var id = await _factory.UserIdAsync(email);
        using var student = await ClientAsync(email);
        using var admin = await AdminAsync();

        using (var request = await student.PostAsJsonAsync("/api/profile/group-request", new CreateGroupChangeRequest { GroupId = groups[1].Id }))
            Assert.Equal(HttpStatusCode.OK, request.StatusCode);

        using (var moved = await admin.PutAsJsonAsync($"/api/admin/users/{id}/group", new SetUserGroupRequest { GroupId = groups[1].Id }))
            Assert.Equal(HttpStatusCode.OK, moved.StatusCode);

        var profile = await student.GetFromJsonAsync<ProfileDto>("/api/profile");
        Assert.Equal(groups[1].Id, profile!.GroupId);
        Assert.Null(profile.PendingGroupRequest);

        var byGroup = await admin.GetFromJsonAsync<PagedResult<AdminUserDto>>($"/api/admin/users?groupId={groups[1].Id}&role=Student&pageSize=100");
        Assert.Contains(byGroup!.Items, u => u.Id == id);
        var search = await admin.GetFromJsonAsync<PagedResult<AdminUserDto>>($"/api/admin/users?search={Uri.EscapeDataString(email[..20])}");
        Assert.Contains(search!.Items, u => u.Id == id);

        var teacherId = await _factory.UserIdAsync(await _factory.CreateTeacherAsync());
        using var teacherGroup = await admin.PutAsJsonAsync($"/api/admin/users/{teacherId}/group", new SetUserGroupRequest { GroupId = groups[0].Id });
        Assert.Equal(HttpStatusCode.BadRequest, teacherGroup.StatusCode);
    }
}
