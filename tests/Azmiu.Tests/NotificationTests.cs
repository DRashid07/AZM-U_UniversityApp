using System.Net;
using System.Net.Http.Json;
using System.Text;
using Azmiu.Api.Notifications;
using Azmiu.Shared.Dtos.Academic;
using Azmiu.Shared.Dtos.Announcements;
using Azmiu.Shared.Dtos.Cloud;
using Azmiu.Shared.Dtos.Notifications;
using Azmiu.Shared.Dtos.Profile;
using Azmiu.Shared.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Azmiu.Tests;

/// <summary>
/// Bildirişlər: buluddakı yeniliklər (tapşırıq, material, qiymət, son tarix), rəsmi elan, oxundu işarəsi və
/// «24 saat qaldı» xatırlatması. Məktublar outbox-dan gəlir; profildə söndürülübsə yalnız zəng qalır.
/// </summary>
public class NotificationTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory;

    public NotificationTests(ApiFactory factory) => _factory = factory;

    private async Task<HttpClient> ClientAsync(string email, string? password = null)
    {
        var auth = await _factory.LoginAsync(_factory.CreateClient(), email, password);
        return _factory.CreateClient(auth.AccessToken);
    }

    /// <summary>Hər test öz qrupunu yaradır — başqa testlərin tələbələri bildiriş saylarını pozmasın.</summary>
    private async Task<int> NewGroupAsync()
    {
        using var admin = await ClientAsync(ApiFactory.AdminEmail, ApiFactory.AdminPassword);
        var faculties = await admin.GetFromJsonAsync<List<FacultyDto>>("/api/academic/faculties");
        using var created = await admin.PostAsJsonAsync("/api/academic/groups", new CreateGroupRequest
        {
            Code = "BİL-" + Random.Shared.Next(10000, 99999),
            Course = 1,
            FacultyId = faculties![0].Id
        });
        return (await created.Content.ReadFromJsonAsync<GroupDto>())!.Id;
    }

    private static async Task<CourseDto> CourseAsync(HttpClient teacher, int groupId)
    {
        using var response = await teacher.PostAsJsonAsync("/api/cloud/courses", new CreateCourseRequest { Subject = "Geodeziya", GroupId = groupId });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<CourseDto>())!;
    }

    private static async Task<AssignmentDto> AssignmentAsync(HttpClient teacher, int courseId, DateTime dueAt)
    {
        using var response = await teacher.PostAsJsonAsync($"/api/cloud/courses/{courseId}/assignments", new CreateAssignmentRequest
        {
            Title = "Nivelirləmə hesabatı",
            DueAt = dueAt
        });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<AssignmentDto>())!;
    }

    [Fact]
    public async Task NewAssignment_NotifiesGroup_AndEmailsOnlyThoseWhoKeepEmailsOn()
    {
        var groupId = await NewGroupAsync();
        var keeps = await _factory.CreateStudentAsync(groupId);
        var muted = await _factory.CreateStudentAsync(groupId);
        var pending = await _factory.CreateStudentAsync(groupId, approval: AccountApproval.Pending);

        using (var mutedClient = await ClientAsync(muted))
        using (var off = await mutedClient.PutAsJsonAsync("/api/profile", new UpdateProfileRequest { FullName = "Səssiz Tələbə", EmailNotifications = false }))
            Assert.Equal(HttpStatusCode.OK, off.StatusCode);

        using var teacher = await ClientAsync(await _factory.CreateTeacherAsync());
        var course = await CourseAsync(teacher, groupId);
        await AssignmentAsync(teacher, course.Id, DateTime.UtcNow.AddDays(5));

        foreach (var email in new[] { keeps, muted })
        {
            using var client = await ClientAsync(email);
            var list = await client.GetFromJsonAsync<NotificationListDto>("/api/notifications");
            var item = Assert.Single(list!.Items, n => n.Type == NotificationTypes.Assignment);
            Assert.Contains("Geodeziya", item.Message);
            Assert.Equal(1, await client.GetFromJsonAsync<int>("/api/notifications/unread-count"));
        }

        // Təsdiq gözləyən hesab qrupun yeniliklərini almır.
        using (var pendingClient = await ClientAsync(pending))
            Assert.Empty((await pendingClient.GetFromJsonAsync<NotificationListDto>("/api/notifications"))!.Items);

        Assert.NotNull(await _factory.Emails.WaitForAsync(keeps, "yeni sərbəst iş"));
        Assert.Null(await _factory.Emails.WaitForAsync(muted, "yeni sərbəst iş", TimeSpan.FromSeconds(2)));
    }

    [Fact]
    public async Task Review_NotifiesStudent_AndReadMarksWorkPerUser()
    {
        var groupId = await NewGroupAsync();
        var studentEmail = await _factory.CreateStudentAsync(groupId);
        using var student = await ClientAsync(studentEmail);
        using var teacher = await ClientAsync(await _factory.CreateTeacherAsync());
        var course = await CourseAsync(teacher, groupId);
        var assignment = await AssignmentAsync(teacher, course.Id, DateTime.UtcNow.AddDays(3));

        var form = new MultipartFormDataContent { { new ByteArrayContent(Encoding.UTF8.GetBytes("%PDF-1.7\nsınaq")), "file", "is.pdf" } };
        using var submitted = await student.PostAsync($"/api/cloud/assignments/{assignment.Id}/submissions", form);
        var submission = (await submitted.Content.ReadFromJsonAsync<SubmissionDto>())!;

        // Müəllimə yalnız saytda bildiriş gedir.
        var teacherList = await teacher.GetFromJsonAsync<NotificationListDto>("/api/notifications");
        Assert.Contains(teacherList!.Items, n => n.Type == NotificationTypes.Submission);

        using (var reviewed = await teacher.PostAsJsonAsync($"/api/cloud/submissions/{submission.Id}/review", new ReviewSubmissionRequest { Score = 9, Feedback = "Səliqəli iş" }))
            Assert.Equal(HttpStatusCode.OK, reviewed.StatusCode);

        var list = await student.GetFromJsonAsync<NotificationListDto>("/api/notifications");
        var grade = Assert.Single(list!.Items, n => n.Type == NotificationTypes.Grade);
        Assert.Contains("9/10", grade.Message);
        var letter = await _factory.Emails.WaitForAsync(studentEmail, "yoxlanıldı");
        Assert.Contains("Səliqəli iş", letter!.Body);

        // Başqasının bildirişini oxunmuş etmək olmur.
        using (var foreign = await teacher.PostAsync($"/api/notifications/{grade.Id}/read", null))
            Assert.Equal(HttpStatusCode.OK, foreign.StatusCode);
        Assert.Equal(list.UnreadCount, await student.GetFromJsonAsync<int>("/api/notifications/unread-count"));

        using (var read = await student.PostAsync($"/api/notifications/{grade.Id}/read", null))
            Assert.Equal(list.UnreadCount - 1, await read.Content.ReadFromJsonAsync<int>());
        using (var all = await student.PostAsync("/api/notifications/read-all", null))
            Assert.Equal(HttpStatusCode.NoContent, all.StatusCode);
        Assert.Equal(0, await student.GetFromJsonAsync<int>("/api/notifications/unread-count"));
    }

    [Fact]
    public async Task DeadlineReminder_GoesOnceToThoseWhoHaveNotSubmitted_AndAgainAfterExtension()
    {
        var groupId = await NewGroupAsync();
        var lazy = await _factory.CreateStudentAsync(groupId);
        var diligent = await _factory.CreateStudentAsync(groupId);
        using var teacher = await ClientAsync(await _factory.CreateTeacherAsync());
        var course = await CourseAsync(teacher, groupId);
        var assignment = await AssignmentAsync(teacher, course.Id, DateTime.UtcNow.AddHours(10));

        using (var diligentClient = await ClientAsync(diligent))
        {
            var form = new MultipartFormDataContent { { new ByteArrayContent(Encoding.UTF8.GetBytes("%PDF-1.7\nhazır")), "file", "hazir.pdf" } };
            using var submitted = await diligentClient.PostAsync($"/api/cloud/assignments/{assignment.Id}/submissions", form);
            Assert.Equal(HttpStatusCode.OK, submitted.StatusCode);
        }

        async Task<int> RemindersFor(string email)
        {
            using var client = await ClientAsync(email);
            var list = await client.GetFromJsonAsync<NotificationListDto>("/api/notifications?limit=100");
            return list!.Items.Count(n => n.Type == NotificationTypes.Deadline && n.Message.Contains(assignment.Title) && n.Title == "Son tarix yaxınlaşır");
        }

        using (var scope = _factory.Services.CreateScope())
        {
            var reminders = scope.ServiceProvider.GetRequiredService<DeadlineReminders>();
            await reminders.RunAsync(DateTime.UtcNow);
            await reminders.RunAsync(DateTime.UtcNow);
        }

        Assert.Equal(1, await RemindersFor(lazy));
        Assert.Equal(0, await RemindersFor(diligent));
        Assert.NotNull(await _factory.Emails.WaitForAsync(lazy, "son tarix yaxınlaşır"));

        // Müəllim son tarixi dəyişir: tələbələrə «uzadıldı» gedir, xatırlatma yeni tarix üçün yenidən işləyir.
        using (var extended = await teacher.PutAsJsonAsync($"/api/cloud/assignments/{assignment.Id}", new CreateAssignmentRequest
               {
                   Title = assignment.Title,
                   DueAt = DateTime.UtcNow.AddHours(20)
               }))
            Assert.Equal(HttpStatusCode.OK, extended.StatusCode);

        using (var lazyClient = await ClientAsync(lazy))
        {
            var list = await lazyClient.GetFromJsonAsync<NotificationListDto>("/api/notifications?limit=100");
            Assert.Contains(list!.Items, n => n.Title == "Son tarix uzadıldı");
        }

        using (var scope = _factory.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<DeadlineReminders>().RunAsync(DateTime.UtcNow);
        Assert.Equal(2, await RemindersFor(lazy));
    }

    [Fact]
    public async Task OfficialAnnouncement_ReachesTargetFacultyOnly()
    {
        using var admin = await ClientAsync(ApiFactory.AdminEmail, ApiFactory.AdminPassword);
        var faculties = (await admin.GetFromJsonAsync<List<FacultyDto>>("/api/academic/faculties"))!;
        var inside = await _factory.CreateStudentAsync(faculties[0].Groups[0].Id);
        var outside = await _factory.CreateStudentAsync(faculties[1].Groups[0].Id);
        var title = "Fakültə iclası " + Guid.NewGuid().ToString("N")[..5];

        using (var created = await admin.PostAsJsonAsync("/api/announcements", new CreateAnnouncementRequest
               {
                   Title = title,
                   Body = "Cümə günü saat 15:00-da fakültənin akt zalında iclas keçiriləcək.",
                   Category = AnnouncementCategory.Event,
                   Official = true,
                   FacultyId = faculties[0].Id
               }))
            Assert.Equal(HttpStatusCode.OK, created.StatusCode);

        using (var insideClient = await ClientAsync(inside))
            Assert.Contains((await insideClient.GetFromJsonAsync<NotificationListDto>("/api/notifications"))!.Items,
                n => n.Type == NotificationTypes.Announcement && n.Title == title && n.Link!.StartsWith("/announcements/"));

        using (var outsideClient = await ClientAsync(outside))
            Assert.DoesNotContain((await outsideClient.GetFromJsonAsync<NotificationListDto>("/api/notifications"))!.Items, n => n.Title == title);

        Assert.NotNull(await _factory.Emails.WaitForAsync(inside, title));
    }

    [Fact]
    public async Task NotificationRows_ArePrunedAfterRetention()
    {
        var email = await _factory.CreateStudentAsync();
        var id = await _factory.UserIdAsync(email);
        await _factory.WithDbAsync(async db =>
        {
            db.Notifications.Add(new Azmiu.Api.Entities.Notification { UserId = id, Type = "info", Title = "Köhnə", Message = "x", IsRead = true, CreatedAt = DateTime.UtcNow.AddDays(-120) });
            db.Notifications.Add(new Azmiu.Api.Entities.Notification { UserId = id, Type = "info", Title = "Köhnə, oxunmamış", Message = "x", CreatedAt = DateTime.UtcNow.AddDays(-120) });
            await db.SaveChangesAsync();
        });

        using (var scope = _factory.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<DeadlineReminders>().RunAsync(DateTime.UtcNow);

        await _factory.WithDbAsync(async db =>
        {
            var titles = await db.Notifications.Where(n => n.UserId == id).Select(n => n.Title).ToListAsync();
            Assert.Equal(new[] { "Köhnə, oxunmamış" }, titles);
        });
    }
}
