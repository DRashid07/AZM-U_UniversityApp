using System.Net;
using System.Net.Http.Json;
using System.Web;
using Azmiu.Shared.Dtos.Academic;
using Azmiu.Shared.Dtos.Auth;
using Azmiu.Shared.Dtos.Notifications;
using Azmiu.Shared.Dtos.Profile;
using Azmiu.Shared.Enums;
using Microsoft.EntityFrameworkCore;

namespace Azmiu.Tests;

/// <summary>Profil: ad və telefon, şifrə və e-poçt dəyişikliyi, hesabın silinməsi, qrup dəyişmə sorğusu.</summary>
public class ProfileTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory;

    public ProfileTests(ApiFactory factory) => _factory = factory;

    private async Task<(HttpClient Client, AuthResponse Auth)> LoginAsync(string email, string? password = null)
    {
        var auth = await _factory.LoginAsync(_factory.CreateClient(), email, password);
        return (_factory.CreateClient(auth.AccessToken), auth);
    }

    private async Task<List<GroupDto>> GroupsAsync()
    {
        using var client = _factory.CreateClient();
        return (await client.GetFromJsonAsync<List<FacultyDto>>("/api/academic/faculties"))!.SelectMany(f => f.Groups).ToList();
    }

    [Fact]
    public async Task Update_NormalizesPhone_AndRejectsBadOne()
    {
        var groups = await GroupsAsync();
        var (client, _) = await LoginAsync(await _factory.CreateStudentAsync(groups[0].Id));
        using var _c = client;

        using (var bad = await client.PutAsJsonAsync("/api/profile", new UpdateProfileRequest { FullName = "Aysel Məmmədova", Phone = "12345" }))
            Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);

        using var ok = await client.PutAsJsonAsync("/api/profile", new UpdateProfileRequest
        {
            FullName = "  Aysel Məmmədova ",
            Phone = "050 123 45 67",
            EmailNotifications = false
        });
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);

        var profile = await client.GetFromJsonAsync<ProfileDto>("/api/profile");
        Assert.Equal("Aysel Məmmədova", profile!.FullName);
        Assert.Equal("+994501234567", profile.Phone);
        Assert.False(profile.EmailNotifications);
        Assert.Equal(groups[0].Code, profile.GroupCode);
        Assert.Contains("Student", profile.Roles);
    }

    [Fact]
    public async Task ChangePassword_RevokesOtherSessions_AndKeepsCurrentOne()
    {
        var email = await _factory.CreateStudentAsync();
        var (client, first) = await LoginAsync(email);
        using var _c = client;

        using (var wrong = await client.PostAsJsonAsync("/api/profile/password", new ChangePasswordRequest
               {
                   CurrentPassword = "Yanlis12345", NewPassword = "Yeni12345a", ConfirmPassword = "Yeni12345a"
               }))
        {
            Assert.Equal(HttpStatusCode.BadRequest, wrong.StatusCode);
            Assert.Contains("yanlış", await ApiError.ReadAsync(wrong));
        }

        using var changed = await client.PostAsJsonAsync("/api/profile/password", new ChangePasswordRequest
        {
            CurrentPassword = ApiFactory.DefaultPassword, NewPassword = "Yeni12345a", ConfirmPassword = "Yeni12345a"
        });
        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
        var session = (await changed.Content.ReadFromJsonAsync<AuthResponse>())!;
        Assert.False(string.IsNullOrEmpty(session.RefreshToken));

        // Köhnə refresh token (başqa cihaz) artıq işləmir, yenisi işləyir.
        using var anonymous = _factory.CreateClient();
        using (var old = await anonymous.PostAsJsonAsync("/api/auth/refresh", new RefreshRequest { RefreshToken = first.RefreshToken }))
            Assert.Equal(HttpStatusCode.Unauthorized, old.StatusCode);
        using (var fresh = await anonymous.PostAsJsonAsync("/api/auth/refresh", new RefreshRequest { RefreshToken = session.RefreshToken }))
            Assert.Equal(HttpStatusCode.OK, fresh.StatusCode);

        await _factory.LoginAsync(anonymous, email, "Yeni12345a");
        Assert.NotNull(await _factory.Emails.WaitForAsync(email, "şifrəniz dəyişdirildi"));
    }

    /// <summary>Oğurluq qoruması qalır: rotasiya ilə əvəzlənmiş token təkrar gəlirsə, bütün sessiyalar bağlanır.</summary>
    [Fact]
    public async Task RotatedTokenReuse_StillEndsAllSessions()
    {
        var auth = await _factory.LoginAsync(_factory.CreateClient(), await _factory.CreateStudentAsync());
        using var client = _factory.CreateClient();

        using var rotated = await client.PostAsJsonAsync("/api/auth/refresh", new RefreshRequest { RefreshToken = auth.RefreshToken });
        var next = (await rotated.Content.ReadFromJsonAsync<AuthResponse>())!;

        using (var reuse = await client.PostAsJsonAsync("/api/auth/refresh", new RefreshRequest { RefreshToken = auth.RefreshToken }))
            Assert.Equal(HttpStatusCode.Unauthorized, reuse.StatusCode);
        using (var victim = await client.PostAsJsonAsync("/api/auth/refresh", new RefreshRequest { RefreshToken = next.RefreshToken }))
            Assert.Equal(HttpStatusCode.Unauthorized, victim.StatusCode);
    }

    [Fact]
    public async Task EmailChange_TakesEffectOnlyAfterLink_AndApprovesUniversityAddress()
    {
        var oldEmail = await _factory.CreateStudentAsync(null, approval: AccountApproval.Pending);
        var (client, _) = await LoginAsync(oldEmail);
        using var _c = client;
        var newEmail = $"yeni_{Guid.NewGuid():N}@azmiu.edu.az";

        using (var wrong = await client.PostAsJsonAsync("/api/profile/email", new ChangeEmailRequest { NewEmail = newEmail, Password = "Yanlis12345" }))
            Assert.Equal(HttpStatusCode.BadRequest, wrong.StatusCode);

        using (var requested = await client.PostAsJsonAsync("/api/profile/email", new ChangeEmailRequest { NewEmail = newEmail, Password = ApiFactory.DefaultPassword }))
            Assert.Equal(HttpStatusCode.OK, requested.StatusCode);

        // Link açılana qədər köhnə ünvan qüvvədədir.
        await _factory.LoginAsync(_factory.CreateClient(), oldEmail);
        Assert.NotNull(await _factory.Emails.WaitForAsync(oldEmail, "e-poçt dəyişikliyi"));

        var letter = await _factory.Emails.WaitForAsync(newEmail, "yeni e-poçt");
        var query = HttpUtility.ParseQueryString(new Uri(ApiFactory.LinkFrom(letter!, "/confirm-email-change")).Query);

        using var anonymous = _factory.CreateClient();
        using (var tampered = await anonymous.PostAsJsonAsync("/api/auth/confirm-email-change", new ConfirmEmailChangeRequest
               {
                   UserId = Guid.Parse(query["userId"]!), Email = "basqa@azmiu.edu.az", Token = query["token"]!
               }))
            Assert.Equal(HttpStatusCode.BadRequest, tampered.StatusCode);

        using (var confirmed = await anonymous.PostAsJsonAsync("/api/auth/confirm-email-change", new ConfirmEmailChangeRequest
               {
                   UserId = Guid.Parse(query["userId"]!), Email = query["email"]!, Token = query["token"]!
               }))
            Assert.Equal(HttpStatusCode.OK, confirmed.StatusCode);

        // Link təkrar açılır (link yoxlayıcısı, ikinci klik): token artıq işlənib, amma dəyişiklik edilib — uğur, «xəta» yox.
        using (var again = await anonymous.PostAsJsonAsync("/api/auth/confirm-email-change", new ConfirmEmailChangeRequest
               {
                   UserId = Guid.Parse(query["userId"]!), Email = query["email"]!, Token = query["token"]!
               }))
            Assert.Equal(HttpStatusCode.OK, again.StatusCode);

        // Eyni id və indiki e-poçt, amma saxta token və son sutkada belə dəyişiklik olmayıbsa — yenə etibarsızdır.
        using (var forged = await anonymous.PostAsJsonAsync("/api/auth/confirm-email-change", new ConfirmEmailChangeRequest
               {
                   UserId = Guid.Parse(query["userId"]!), Email = oldEmail, Token = query["token"]!
               }))
            Assert.Equal(HttpStatusCode.BadRequest, forged.StatusCode);

        var (after, auth) = await LoginAsync(newEmail);
        using var _a = after;
        Assert.Equal(AccountApproval.Approved, auth.User.Approval);

        using var oldLogin = await anonymous.PostAsJsonAsync("/api/auth/login", new LoginRequest { Email = oldEmail, Password = ApiFactory.DefaultPassword });
        Assert.Equal(HttpStatusCode.Unauthorized, oldLogin.StatusCode);
        Assert.NotNull(await _factory.Emails.WaitForAsync(oldEmail, "dəyişdirildi"));
    }

    [Fact]
    public async Task DeleteAccount_RemovesUserAndTheirData()
    {
        var email = await _factory.CreateStudentAsync((await GroupsAsync())[0].Id);
        var (client, auth) = await LoginAsync(email);
        using var _c = client;

        using (var created = await client.PostAsJsonAsync("/api/announcements", new Azmiu.Shared.Dtos.Announcements.CreateAnnouncementRequest
               {
                   Title = "Silinəcək elan", Body = "Hesab silinəndə bu elan da getməlidir.", Category = AnnouncementCategory.Other
               }))
            Assert.Equal(HttpStatusCode.OK, created.StatusCode);

        using (var noWord = await DeleteAsync(client, new DeleteAccountRequest { Password = ApiFactory.DefaultPassword, Confirmation = "bəli" }))
            Assert.Equal(HttpStatusCode.BadRequest, noWord.StatusCode);

        using (var deleted = await DeleteAsync(client, new DeleteAccountRequest { Password = ApiFactory.DefaultPassword, Confirmation = "sil" }))
            Assert.Equal(HttpStatusCode.OK, deleted.StatusCode);

        await _factory.WithDbAsync(async db =>
        {
            Assert.False(await db.Users.AnyAsync(u => u.Id == auth.User.Id));
            Assert.False(await db.Announcements.AnyAsync(a => a.AuthorId == auth.User.Id));
        });

        using var login = await _factory.CreateClient().PostAsJsonAsync("/api/auth/login", new LoginRequest { Email = email, Password = ApiFactory.DefaultPassword });
        Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);
        Assert.NotNull(await _factory.Emails.WaitForAsync(email, "hesabınız silindi"));
    }

    [Fact]
    public async Task DeleteAccount_IsRefusedForAdmins()
    {
        var (admin, _) = await LoginAsync(ApiFactory.AdminEmail, ApiFactory.AdminPassword);
        using var _a = admin;
        using var response = await DeleteAsync(admin, new DeleteAccountRequest { Password = ApiFactory.AdminPassword, Confirmation = "SİL" });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("Admin", await ApiError.ReadAsync(response));
    }

    [Fact]
    public async Task GroupChange_IsRequestedByStudent_AndDecidedByAdmin()
    {
        var groups = await GroupsAsync();
        var email = await _factory.CreateStudentAsync(groups[0].Id);
        var (student, _) = await LoginAsync(email);
        var (admin, _) = await LoginAsync(ApiFactory.AdminEmail, ApiFactory.AdminPassword);
        using var _s = student;
        using var _a = admin;

        using (var same = await student.PostAsJsonAsync("/api/profile/group-request", new CreateGroupChangeRequest { GroupId = groups[0].Id }))
            Assert.Equal(HttpStatusCode.BadRequest, same.StatusCode);

        using var created = await student.PostAsJsonAsync("/api/profile/group-request", new CreateGroupChangeRequest { GroupId = groups[1].Id, Reason = "Yeni axın" });
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        var request = (await created.Content.ReadFromJsonAsync<GroupChangeRequestDto>())!;
        Assert.Equal(groups[0].Code, request.FromGroupCode);

        using (var twice = await student.PostAsJsonAsync("/api/profile/group-request", new CreateGroupChangeRequest { GroupId = groups[2].Id }))
            Assert.Equal(HttpStatusCode.BadRequest, twice.StatusCode);

        // Sorğu gözləyərkən qrup dəyişmir; admin təsdiq edəndə dəyişir.
        Assert.Equal(groups[0].Id, (await student.GetFromJsonAsync<ProfileDto>("/api/profile"))!.GroupId);
        var pending = await admin.GetFromJsonAsync<List<GroupChangeRequestDto>>("/api/admin/group-requests?status=Pending");
        Assert.Contains(pending!, r => r.Id == request.Id && r.ToGroupCode == groups[1].Code);

        using (var approved = await admin.PostAsync($"/api/admin/group-requests/{request.Id}/approve", null))
            Assert.Equal(HttpStatusCode.OK, approved.StatusCode);

        var profile = await student.GetFromJsonAsync<ProfileDto>("/api/profile");
        Assert.Equal(groups[1].Id, profile!.GroupId);
        Assert.Null(profile.PendingGroupRequest);

        var notifications = await student.GetFromJsonAsync<NotificationListDto>("/api/notifications");
        Assert.Contains(notifications!.Items, n => n.Type == NotificationTypes.GroupRequest && n.Title.Contains("təsdiqləndi"));

        // İkinci sorğu rədd edilir, qrup yerində qalır; ləğv də işləyir.
        using (var second = await student.PostAsJsonAsync("/api/profile/group-request", new CreateGroupChangeRequest { GroupId = groups[2].Id }))
        {
            var id = (await second.Content.ReadFromJsonAsync<GroupChangeRequestDto>())!.Id;
            using var rejected = await admin.PostAsJsonAsync($"/api/admin/group-requests/{id}/reject", new { note = "Sənəd lazımdır" });
            Assert.Equal(HttpStatusCode.OK, rejected.StatusCode);
        }
        Assert.Equal(groups[1].Id, (await student.GetFromJsonAsync<ProfileDto>("/api/profile"))!.GroupId);

        using (var third = await student.PostAsJsonAsync("/api/profile/group-request", new CreateGroupChangeRequest { GroupId = groups[2].Id }))
            Assert.Equal(HttpStatusCode.OK, third.StatusCode);
        using (var cancelled = await student.DeleteAsync("/api/profile/group-request"))
            Assert.Equal(HttpStatusCode.OK, cancelled.StatusCode);
    }

    private static Task<HttpResponseMessage> DeleteAsync(HttpClient client, DeleteAccountRequest request) =>
        client.SendAsync(new HttpRequestMessage(HttpMethod.Delete, "/api/profile") { Content = JsonContent.Create(request) });
}
