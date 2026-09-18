using System.Net;
using System.Net.Http.Json;
using System.Text;
using Azmiu.Shared.Dtos;
using Azmiu.Shared.Dtos.Academic;
using Azmiu.Shared.Dtos.Admin;
using Azmiu.Shared.Dtos.Announcements;
using Azmiu.Shared.Dtos.Cloud;
using Azmiu.Shared.Dtos.Notifications;
using Azmiu.Shared.Enums;
using Microsoft.EntityFrameworkCore;

namespace Azmiu.Tests;

/// <summary>
/// Redaktə: fakültə, qrup (və yeni tədris ilində kurs), elan, fənn, material və tapşırıq — son tarixin uzadılması da.
/// Şikayət: tələbə elanı bildirir, admin qərar verir.
/// </summary>
public class EditingTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory;

    public EditingTests(ApiFactory factory) => _factory = factory;

    private async Task<HttpClient> ClientAsync(string email, string? password = null)
    {
        var auth = await _factory.LoginAsync(_factory.CreateClient(), email, password);
        return _factory.CreateClient(auth.AccessToken);
    }

    private Task<HttpClient> AdminAsync() => ClientAsync(ApiFactory.AdminEmail, ApiFactory.AdminPassword);

    private static async Task<T> ReadAsync<T>(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, $"{(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }

    [Fact]
    public async Task FacultyAndGroup_CanBeRenamed_WithoutLosingStudents()
    {
        using var admin = await AdminAsync();
        using var createdFaculty = await admin.PostAsJsonAsync("/api/academic/faculties", new CreateFacultyRequest { Name = "Redaktə fakültəsi " + Guid.NewGuid().ToString("N")[..4] });
        var faculty = await ReadAsync<FacultyDto>(createdFaculty);
        var faculties = (await admin.GetFromJsonAsync<List<FacultyDto>>("/api/academic/faculties"))!;

        using (var duplicate = await admin.PutAsJsonAsync($"/api/academic/faculties/{faculty.Id}", new CreateFacultyRequest { Name = faculties.First(f => f.Id != faculty.Id).Name }))
            Assert.Equal(HttpStatusCode.BadRequest, duplicate.StatusCode);

        var newName = "Yeni ad " + Guid.NewGuid().ToString("N")[..4];
        using (var renamed = await admin.PutAsJsonAsync($"/api/academic/faculties/{faculty.Id}", new CreateFacultyRequest { Name = newName }))
            Assert.Equal(newName, (await ReadAsync<FacultyDto>(renamed)).Name);

        using var createdGroup = await admin.PostAsJsonAsync("/api/academic/groups", new CreateGroupRequest { Code = "RD-" + Random.Shared.Next(1000, 9999), Course = 1, FacultyId = faculty.Id });
        var group = await ReadAsync<GroupDto>(createdGroup);
        var student = await _factory.CreateStudentAsync(group.Id);

        var code = "RD-" + Random.Shared.Next(1000, 9999);
        using (var updated = await admin.PutAsJsonAsync($"/api/academic/groups/{group.Id}", new CreateGroupRequest { Code = code.ToLowerInvariant(), Course = 2, FacultyId = faculty.Id }))
        {
            var dto = await ReadAsync<GroupDto>(updated);
            Assert.Equal(code, dto.Code);
            Assert.Equal(2, dto.Course);
        }

        using (var clash = await admin.PutAsJsonAsync($"/api/academic/groups/{group.Id}", new CreateGroupRequest { Code = faculties.SelectMany(f => f.Groups).First().Code, Course = 2, FacultyId = faculty.Id }))
            Assert.Equal(HttpStatusCode.BadRequest, clash.StatusCode);

        await _factory.WithDbAsync(async db => Assert.Equal(group.Id, (await db.Users.SingleAsync(u => u.Email == student)).GroupId));
    }

    [Fact]
    public async Task AdvanceCourses_MovesEveryGroupUpButTheLastCourse()
    {
        using var admin = await AdminAsync();
        var faculties = (await admin.GetFromJsonAsync<List<FacultyDto>>("/api/academic/faculties"))!;
        using var createdLast = await admin.PostAsJsonAsync("/api/academic/groups", new CreateGroupRequest { Code = "MZ-" + Random.Shared.Next(1000, 9999), Course = 6, FacultyId = faculties[0].Id });
        var last = await ReadAsync<GroupDto>(createdLast);
        var before = faculties.SelectMany(f => f.Groups).ToDictionary(g => g.Id, g => g.Course);

        using var advanced = await admin.PostAsync("/api/academic/groups/advance-course", null);
        var result = await ReadAsync<AdvanceCoursesResultDto>(advanced);
        Assert.Contains(last.Code, result.AtLastCourse);

        var after = (await admin.GetFromJsonAsync<List<FacultyDto>>("/api/academic/faculties"))!.SelectMany(f => f.Groups).ToDictionary(g => g.Id, g => g.Course);
        Assert.Equal(6, after[last.Id]);
        Assert.All(before.Where(b => b.Value < 6), b => Assert.Equal(b.Value + 1, after[b.Key]));
    }

    [Fact]
    public async Task Announcement_IsEditableByAuthorAndAdmin_Only()
    {
        var author = await _factory.CreateStudentAsync();
        using var authorClient = await ClientAsync(author);
        using var created = await authorClient.PostAsJsonAsync("/api/announcements", new CreateAnnouncementRequest
        {
            Title = "Açar tapılıb", Body = "II korpusda açar dəsti tapılıb.", Category = AnnouncementCategory.LostFound, ContactInfo = "Otaq 214"
        });
        var announcement = await ReadAsync<AnnouncementDto>(created);
        Assert.True(announcement.CanEdit);
        Assert.Null(announcement.UpdatedAt);

        var edit = new CreateAnnouncementRequest
        {
            Title = "Açar sahibinə qaytarıldı", Body = "Açar dəsti sahibinə qaytarıldı, təşəkkürlər.", Category = AnnouncementCategory.LostFound
        };
        using (var byAuthor = await authorClient.PutAsJsonAsync($"/api/announcements/{announcement.Id}", edit))
        {
            var dto = await ReadAsync<AnnouncementDto>(byAuthor);
            Assert.Equal(edit.Title, dto.Title);
            Assert.NotNull(dto.UpdatedAt);
            Assert.Equal(AnnouncementSource.Student, dto.Source);
        }

        // Tələbə elanına universitet kateqoriyası qoyulmur; başqa tələbə redaktə edə bilməz.
        using (var wrongCategory = await authorClient.PutAsJsonAsync($"/api/announcements/{announcement.Id}", new CreateAnnouncementRequest
               {
                   Title = edit.Title, Body = edit.Body, Category = AnnouncementCategory.Exam
               }))
            Assert.Equal(HttpStatusCode.BadRequest, wrongCategory.StatusCode);

        using (var stranger = await ClientAsync(await _factory.CreateStudentAsync()))
        using (var forbidden = await stranger.PutAsJsonAsync($"/api/announcements/{announcement.Id}", edit))
            Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);

        using var admin = await AdminAsync();
        using (var byAdmin = await admin.PutAsJsonAsync($"/api/announcements/{announcement.Id}", edit))
            Assert.Equal(HttpStatusCode.OK, byAdmin.StatusCode);

        var log = await admin.GetFromJsonAsync<PagedResult<AuditLogDto>>($"/api/admin/audit?action={AuditActions.AnnouncementUpdated}&pageSize=50");
        Assert.Contains(log!.Items, a => a.EntityId == announcement.Id.ToString());
    }

    [Fact]
    public async Task Assignment_DeadlineCanBeExtended_EvenAfterItPassed()
    {
        using var admin = await AdminAsync();
        var groupId = (await admin.GetFromJsonAsync<List<FacultyDto>>("/api/academic/faculties"))!.SelectMany(f => f.Groups).Last().Id;
        var studentEmail = await _factory.CreateStudentAsync(groupId);
        using var student = await ClientAsync(studentEmail);
        using var teacher = await ClientAsync(await _factory.CreateTeacherAsync());

        using var createdCourse = await teacher.PostAsJsonAsync("/api/cloud/courses", new CreateCourseRequest { Subject = "Fizika", GroupId = groupId });
        var course = await ReadAsync<CourseDto>(createdCourse);
        using (var renamed = await teacher.PutAsJsonAsync($"/api/cloud/courses/{course.Id}", new UpdateCourseRequest { Subject = "Fizika II" }))
            Assert.Equal("Fizika II", (await ReadAsync<CourseDto>(renamed)).Subject);

        var material = new MultipartFormDataContent { { new ByteArrayContent(Encoding.UTF8.GetBytes("%PDF-1.7\nmühazirə")), "file", "muhazire-1.pdf" } };
        using var uploaded = await teacher.PostAsync($"/api/cloud/courses/{course.Id}/materials", material);
        var materialDto = await ReadAsync<MaterialDto>(uploaded);
        using (var retitled = await teacher.PutAsJsonAsync($"/api/cloud/materials/{materialDto.Id}", new UpdateMaterialRequest { Title = "1-ci mühazirə: kinematika" }))
            Assert.Equal("1-ci mühazirə: kinematika", (await ReadAsync<MaterialDto>(retitled)).Title);

        using var createdAssignment = await teacher.PostAsJsonAsync($"/api/cloud/courses/{course.Id}/assignments", new CreateAssignmentRequest { Title = "Laboratoriya hesabatı", DueAt = DateTime.UtcNow.AddDays(1) });
        var assignment = await ReadAsync<AssignmentDto>(createdAssignment);

        // Son tarix keçib — iş qəbul olunmur.
        await _factory.WithDbAsync(db => db.Assignments.Where(a => a.Id == assignment.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(a => a.DueAt, DateTime.UtcNow.AddHours(-1))));
        var late = new MultipartFormDataContent { { new ByteArrayContent(Encoding.UTF8.GetBytes("%PDF-1.7\ngecikmiş")), "file", "hesabat.pdf" } };
        using (var closed = await student.PostAsync($"/api/cloud/assignments/{assignment.Id}/submissions", late))
            Assert.Equal(HttpStatusCode.BadRequest, closed.StatusCode);

        using (var past = await teacher.PutAsJsonAsync($"/api/cloud/assignments/{assignment.Id}", new CreateAssignmentRequest { Title = assignment.Title, DueAt = DateTime.UtcNow.AddMinutes(-5) }))
            Assert.Equal(HttpStatusCode.BadRequest, past.StatusCode);

        using (var extended = await teacher.PutAsJsonAsync($"/api/cloud/assignments/{assignment.Id}", new CreateAssignmentRequest
               {
                   Title = "Laboratoriya hesabatı (yenilənib)", Description = "Qrafikləri də əlavə edin.", DueAt = DateTime.UtcNow.AddDays(2)
               }))
        {
            var dto = await ReadAsync<AssignmentDto>(extended);
            Assert.False(dto.IsClosed);
            Assert.Equal("Qrafikləri də əlavə edin.", dto.Description);
        }

        var retry = new MultipartFormDataContent { { new ByteArrayContent(Encoding.UTF8.GetBytes("%PDF-1.7\nvaxtında")), "file", "hesabat.pdf" } };
        using (var accepted = await student.PostAsync($"/api/cloud/assignments/{assignment.Id}/submissions", retry))
            Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);

        using (var otherTeacher = await ClientAsync(await _factory.CreateTeacherAsync()))
        using (var forbidden = await otherTeacher.PutAsJsonAsync($"/api/cloud/assignments/{assignment.Id}", new CreateAssignmentRequest { Title = "Oğurluq", DueAt = DateTime.UtcNow.AddDays(9) }))
            Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
    }

    [Fact]
    public async Task Report_IsDecidedOnceForAllReportersOfTheAnnouncement()
    {
        var author = await _factory.CreateStudentAsync();
        using var authorClient = await ClientAsync(author);
        using var created = await authorClient.PostAsJsonAsync("/api/announcements", new CreateAnnouncementRequest
        {
            Title = "Ucuz kurslar!!!", Body = "Reklam mətni, reklam mətni, reklam mətni.", Category = AnnouncementCategory.Other
        });
        var announcement = await ReadAsync<AnnouncementDto>(created);

        using (var own = await authorClient.PostAsJsonAsync($"/api/announcements/{announcement.Id}/report", new CreateReportRequest { Reason = ReportReason.Spam }))
            Assert.Equal(HttpStatusCode.BadRequest, own.StatusCode);

        var reporters = new List<HttpClient>();
        for (var i = 0; i < 2; i++)
        {
            var reporter = await ClientAsync(await _factory.CreateStudentAsync());
            reporters.Add(reporter);
            using var reported = await reporter.PostAsJsonAsync($"/api/announcements/{announcement.Id}/report", new CreateReportRequest { Reason = ReportReason.Advertising, Comment = "Reklamdır" });
            Assert.Equal(HttpStatusCode.OK, reported.StatusCode);
        }

        using (var twice = await reporters[0].PostAsJsonAsync($"/api/announcements/{announcement.Id}/report", new CreateReportRequest { Reason = ReportReason.Spam }))
            Assert.Equal(HttpStatusCode.BadRequest, twice.StatusCode);

        using (var pending = await ClientAsync(await _factory.CreateStudentAsync(null, approval: AccountApproval.Pending)))
        using (var forbidden = await pending.PostAsJsonAsync($"/api/announcements/{announcement.Id}/report", new CreateReportRequest { Reason = ReportReason.Spam }))
            Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);

        using var admin = await AdminAsync();
        var open = await admin.GetFromJsonAsync<List<ReportDto>>("/api/admin/reports?status=Open");
        var report = open!.First(r => r.AnnouncementId == announcement.Id);
        Assert.Equal(2, report.OpenReportsForAnnouncement);
        Assert.Equal(ReportReason.Advertising, report.Reason);

        using (var resolved = await admin.PostAsJsonAsync($"/api/admin/reports/{report.Id}/resolve", new ResolveReportRequest { DeleteAnnouncement = true }))
            Assert.Equal(HttpStatusCode.OK, resolved.StatusCode);

        using (var gone = await _factory.CreateClient().GetAsync($"/api/announcements/{announcement.Id}"))
            Assert.Equal(HttpStatusCode.NotFound, gone.StatusCode);

        // Şikayətlər elanla silinmir: hər ikisi qəbul edilib, başlıq qalıb, şikayətçilərə bildiriş gedib.
        var all = await admin.GetFromJsonAsync<List<ReportDto>>("/api/admin/reports");
        var closed = all!.Where(r => r.AnnouncementTitle == announcement.Title).ToList();
        Assert.Equal(2, closed.Count);
        Assert.All(closed, r => Assert.Equal(ReportStatus.Resolved, r.Status));
        Assert.All(closed, r => Assert.Null(r.AnnouncementId));

        foreach (var reporter in reporters)
        {
            var list = await reporter.GetFromJsonAsync<NotificationListDto>("/api/notifications");
            Assert.Contains(list!.Items, n => n.Type == NotificationTypes.Report && n.Title.Contains("qəbul"));
            reporter.Dispose();
        }
    }

    [Fact]
    public async Task Report_Dismissal_KeepsAnnouncement()
    {
        using var authorClient = await ClientAsync(await _factory.CreateStudentAsync());
        using var created = await authorClient.PostAsJsonAsync("/api/announcements", new CreateAnnouncementRequest
        {
            Title = "Dərnək toplantısı", Body = "Memarlıq dərnəyinin ilk toplantısı cümə günüdür.", Category = AnnouncementCategory.Club
        });
        var announcement = await ReadAsync<AnnouncementDto>(created);

        using var reporter = await ClientAsync(await _factory.CreateStudentAsync());
        using (var reported = await reporter.PostAsJsonAsync($"/api/announcements/{announcement.Id}/report", new CreateReportRequest { Reason = ReportReason.Other }))
            Assert.Equal(HttpStatusCode.OK, reported.StatusCode);

        using var admin = await AdminAsync();
        var report = (await admin.GetFromJsonAsync<List<ReportDto>>("/api/admin/reports?status=Open"))!.First(r => r.AnnouncementId == announcement.Id);
        using (var dismissed = await admin.PostAsJsonAsync($"/api/admin/reports/{report.Id}/dismiss", new AdminNoteRequest { Note = "Qayda pozuntusu yoxdur" }))
            Assert.Equal(HttpStatusCode.OK, dismissed.StatusCode);

        using (var kept = await _factory.CreateClient().GetAsync($"/api/announcements/{announcement.Id}"))
            Assert.Equal(HttpStatusCode.OK, kept.StatusCode);
        using (var again = await admin.PostAsJsonAsync($"/api/admin/reports/{report.Id}/dismiss", new AdminNoteRequest()))
            Assert.Equal(HttpStatusCode.BadRequest, again.StatusCode);
    }
}
