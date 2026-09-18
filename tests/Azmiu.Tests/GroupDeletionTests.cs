using System.Net;
using System.Net.Http.Json;
using Azmiu.Api.Entities;
using Azmiu.Shared.Dtos.Academic;
using Azmiu.Shared.Dtos.Auth;
using Microsoft.EntityFrameworkCore;

namespace Azmiu.Tests;

/// <summary>
/// Qrup silinəndə admin nələrin gedəcəyini əvvəlcədən görür, qrupsuz qalan tələbə isə dalana düşmür —
/// özünə yeni qrup seçir.
/// </summary>
public class GroupDeletionTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory;

    public GroupDeletionTests(ApiFactory factory) => _factory = factory;

    private async Task<HttpClient> ClientAsync(string email, string? password = null)
    {
        var auth = await _factory.LoginAsync(_factory.CreateClient(), email, password);
        return _factory.CreateClient(auth.AccessToken);
    }

    private Task<HttpClient> AdminClientAsync() => ClientAsync(ApiFactory.AdminEmail, ApiFactory.AdminPassword);

    private static async Task<GroupDto> CreateGroupAsync(HttpClient admin)
    {
        var faculties = await admin.GetFromJsonAsync<List<FacultyDto>>("/api/academic/faculties");
        using var response = await admin.PostAsJsonAsync("/api/academic/groups", new CreateGroupRequest
        {
            Code = "SİL-" + Random.Shared.Next(1000, 9999),
            Course = 2,
            FacultyId = faculties!.First().Id
        });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<GroupDto>())!;
    }

    [Fact]
    public async Task Usage_CountsEverythingThatGoesWithTheGroup()
    {
        using var admin = await AdminClientAsync();
        var group = await CreateGroupAsync(admin);

        var studentEmail = await _factory.CreateStudentAsync(group.Id);
        var teacherEmail = await _factory.CreateTeacherAsync();

        // Bulud məzmunu birbaşa bazaya yazılır — fayl yükləmə axını CloudTests-də yoxlanılır.
        await _factory.WithDbAsync(async db =>
        {
            var teacherId = await db.Users.Where(u => u.Email == teacherEmail).Select(u => u.Id).SingleAsync();
            var studentId = await db.Users.Where(u => u.Email == studentEmail).Select(u => u.Id).SingleAsync();

            var course = new Course { TeacherId = teacherId, GroupId = group.Id, Subject = "Silinən fənn" };
            course.Materials.Add(new CourseMaterial { Title = "Mühazirə 1", StoragePath = "x/1.pdf", FileName = "1.pdf", UploadedById = teacherId });
            course.Materials.Add(new CourseMaterial { Title = "Mühazirə 2", StoragePath = "x/2.pdf", FileName = "2.pdf", UploadedById = teacherId });
            var assignment = new Assignment { Title = "Sərbəst iş", DueAt = DateTime.UtcNow.AddDays(3) };
            assignment.Submissions.Add(new Submission { StudentId = studentId, StoragePath = "x/s.pdf", FileName = "s.pdf" });
            course.Assignments.Add(assignment);

            db.Courses.Add(course);
            db.Lessons.Add(new Lesson { GroupId = group.Id, DayOfWeek = 2, PairNumber = 1, Subject = "Fizika", StartTime = new(8, 30), EndTime = new(9, 50) });
            await db.SaveChangesAsync();
        });

        var usage = await admin.GetFromJsonAsync<GroupUsageDto>($"/api/academic/groups/{group.Id}/usage");

        Assert.Equal(group.Code, usage!.Code);
        Assert.Equal(1, usage.Lessons);
        Assert.Equal(1, usage.Students);
        Assert.Equal(1, usage.Courses);
        Assert.Equal(2, usage.Materials);
        Assert.Equal(1, usage.Assignments);
        Assert.Equal(1, usage.Submissions);

        using var missing = await admin.GetAsync("/api/academic/groups/999999/usage");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);

        using var student = await ClientAsync(studentEmail);
        using var forbidden = await student.GetAsync($"/api/academic/groups/{group.Id}/usage");
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
    }

    [Fact]
    public async Task StudentOfDeletedGroup_ChoosesNewGroup_OnlyOnce()
    {
        using var admin = await AdminClientAsync();
        var doomed = await CreateGroupAsync(admin);
        var target = await CreateGroupAsync(admin);
        var email = await _factory.CreateStudentAsync(doomed.Id);

        using (var deleted = await admin.DeleteAsync($"/api/academic/groups/{doomed.Id}"))
            Assert.Equal(HttpStatusCode.OK, deleted.StatusCode);

        using var student = await ClientAsync(email);
        var me = await student.GetFromJsonAsync<UserDto>("/api/auth/me");
        Assert.Null(me!.GroupId);

        using (var unknown = await student.PutAsJsonAsync("/api/auth/me/group", new ChooseGroupRequest { GroupId = doomed.Id }))
            Assert.Equal(HttpStatusCode.BadRequest, unknown.StatusCode);

        using (var chosen = await student.PutAsJsonAsync("/api/auth/me/group", new ChooseGroupRequest { GroupId = target.Id }))
        {
            Assert.Equal(HttpStatusCode.OK, chosen.StatusCode);
            var updated = (await chosen.Content.ReadFromJsonAsync<UserDto>())!;
            Assert.Equal(target.Id, updated.GroupId);
            Assert.Equal(target.Code, updated.GroupCode);
        }

        // Qrupu olan tələbə başqa qrupa keçə bilməz — əks halda başqa qrupların buludunu gəzərdi.
        var other = (await admin.GetFromJsonAsync<List<FacultyDto>>("/api/academic/faculties"))!
            .SelectMany(f => f.Groups).First(g => g.Id != target.Id);
        using var again = await student.PutAsJsonAsync("/api/auth/me/group", new ChooseGroupRequest { GroupId = other.Id });
        Assert.Equal(HttpStatusCode.BadRequest, again.StatusCode);
        Assert.Equal(target.Id, (await student.GetFromJsonAsync<UserDto>("/api/auth/me"))!.GroupId);
    }

    [Fact]
    public async Task ChooseGroup_IsOnlyForStudents()
    {
        using var teacher = await ClientAsync(await _factory.CreateTeacherAsync());
        using var response = await teacher.PutAsJsonAsync("/api/auth/me/group", new ChooseGroupRequest { GroupId = 1 });
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }
}
