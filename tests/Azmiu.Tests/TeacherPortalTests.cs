using System.Net;
using System.Net.Http.Json;
using Azmiu.Shared.Academic;
using Azmiu.Shared.Dtos;
using Azmiu.Shared.Dtos.Academic;
using Azmiu.Shared.Dtos.Announcements;
using Azmiu.Shared.Dtos.Schedule;
using Azmiu.Shared.Enums;
using Microsoft.EntityFrameworkCore;

namespace Azmiu.Tests;

/// <summary>
/// Müəllimin portalda öz yeri: dərs müəllim hesabına bağlanır və onun öz cədvəlində görünür,
/// müəllimin elanı isə tələbə elanı kimi yox, universitet lentində «Müəllim elanı» kimi çıxır.
/// </summary>
public class TeacherPortalTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory;

    public TeacherPortalTests(ApiFactory factory) => _factory = factory;

    private async Task<(HttpClient Client, Guid Id)> LoginAsync(string email, string? password = null)
    {
        var auth = await _factory.LoginAsync(_factory.CreateClient(), email, password);
        return (_factory.CreateClient(auth.AccessToken), auth.User.Id);
    }

    private async Task<HttpClient> AdminClientAsync() => (await LoginAsync(ApiFactory.AdminEmail, ApiFactory.AdminPassword)).Client;

    private static async Task<List<GroupDto>> GroupsAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<List<FacultyDto>>("/api/academic/faculties"))!.SelectMany(f => f.Groups).ToList();

    /// <summary>Qrupun cədvəlində boş para: toqquşma yoxlaması testə mane olmasın.</summary>
    private static LessonUpsertRequest FreeSlot(int groupId, Guid? teacherId, string? teacherName = null, int pair = 5) => new()
    {
        GroupId = groupId,
        DayOfWeek = 6,
        PairNumber = pair,
        StartTime = SemesterCalendar.BellFor(pair).Start,
        EndTime = SemesterCalendar.BellFor(pair).End,
        Subject = "Axın mühazirəsi " + Guid.NewGuid().ToString("N")[..4],
        Teacher = teacherName,
        TeacherId = teacherId,
        LessonType = LessonType.Lecture,
        WeekType = WeekType.Both
    };

    [Fact]
    public async Task LinkedLessons_AppearInTeachersOwnSchedule_WithGroupCodes()
    {
        using var admin = await AdminClientAsync();
        var (teacher, teacherId) = await LoginAsync(await _factory.CreateTeacherAsync());
        using var _ = teacher;
        var groups = (await GroupsAsync(admin)).Take(2).ToList();

        // Eyni vaxtda iki qrupa mühazirə (axın) — müəllim üçün bu toqquşma deyil.
        var subject = "Axın " + Guid.NewGuid().ToString("N")[..4];
        foreach (var group in groups)
        {
            var request = FreeSlot(group.Id, teacherId);
            request.Subject = subject;
            using var created = await admin.PostAsJsonAsync("/api/schedule/lessons", request);
            Assert.Equal(HttpStatusCode.OK, created.StatusCode);

            // Ad yazılmayıbsa, cədvəldə hesabdakı ad göstərilir.
            Assert.Equal("Test Müəllim", (await created.Content.ReadFromJsonAsync<LessonDto>())!.Teacher);
        }

        var mine = await teacher.GetFromJsonAsync<TeacherScheduleDto>("/api/schedule/mine");

        Assert.Equal("Test Müəllim", mine!.TeacherName);
        Assert.Equal(2, mine.Lessons.Count);
        Assert.All(mine.Lessons, l => Assert.Equal(teacherId, l.TeacherId));
        Assert.Equal(groups.Select(g => g.Code).OrderBy(c => c, StringComparer.Ordinal),
            mine.Lessons.Select(l => l.GroupCode!).OrderBy(c => c, StringComparer.Ordinal));
        Assert.NotEqual(default, mine.Week.SemesterEnd);
    }

    [Fact]
    public async Task Lesson_CannotBeLinkedToNonTeacherAccount()
    {
        using var admin = await AdminClientAsync();
        var (student, studentId) = await LoginAsync(await _factory.CreateStudentAsync());
        using var _ = student;
        var group = (await GroupsAsync(admin)).Last();

        using var response = await admin.PostAsJsonAsync("/api/schedule/lessons", FreeSlot(group.Id, studentId, "Kimsə"));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("Müəllim hesabı", await ApiError.ReadAsync(response));

        using var forbidden = await student.GetAsync("/api/schedule/mine");
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
    }

    [Fact]
    public async Task DeletingTeacherAccount_KeepsLessonButUnlinksIt()
    {
        using var admin = await AdminClientAsync();
        var (teacher, teacherId) = await LoginAsync(await _factory.CreateTeacherAsync());
        teacher.Dispose();
        var group = (await GroupsAsync(admin))[1];

        using var created = await admin.PostAsJsonAsync("/api/schedule/lessons", FreeSlot(group.Id, teacherId, "dos. T. Müəllim", pair: 6));
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        var lesson = (await created.Content.ReadFromJsonAsync<LessonDto>())!;

        using (var deleted = await admin.DeleteAsync($"/api/admin/teachers/{teacherId}"))
            Assert.Equal(HttpStatusCode.OK, deleted.StatusCode);

        await _factory.WithDbAsync(async db =>
        {
            var stored = await db.Lessons.AsNoTracking().SingleAsync(l => l.Id == lesson.Id);
            Assert.Null(stored.TeacherId);
            Assert.Equal("dos. T. Müəllim", stored.Teacher);
        });
    }

    [Fact]
    public async Task TeacherAnnouncement_IsTeacherSource_InUniversityFeed()
    {
        var (teacher, _) = await LoginAsync(await _factory.CreateTeacherAsync());
        using var client = teacher;

        using (var studentCategory = await client.PostAsJsonAsync("/api/announcements", new CreateAnnouncementRequest
               {
                   Title = "Kitab satıram",
                   Body = "Materiallar müqaviməti dərsliyi, yaxşı vəziyyətdə.",
                   Category = AnnouncementCategory.StudyMaterials
               }))
            Assert.Equal(HttpStatusCode.BadRequest, studentCategory.StatusCode);

        var title = "Sabahkı mühazirə " + Guid.NewGuid().ToString("N")[..6];
        using var created = await client.PostAsJsonAsync("/api/announcements", new CreateAnnouncementRequest
        {
            Title = title,
            Body = "Sabahkı mühazirə 305-ci otaqda keçiriləcək.",
            Category = AnnouncementCategory.Academic,
            ContactInfo = "Kafedra",
            Official = true
        });
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        var announcement = (await created.Content.ReadFromJsonAsync<AnnouncementDto>())!;

        // Müəllim «rəsmi» seçsə də rəsmi elan yaratmır; əlaqə sahəsi universitet elanında olmur.
        Assert.Equal(AnnouncementSource.Teacher, announcement.Source);
        Assert.Null(announcement.ContactInfo);

        using var anonymous = _factory.CreateClient();
        var university = await anonymous.GetFromJsonAsync<PagedResult<AnnouncementDto>>($"/api/announcements?source=University&search={Uri.EscapeDataString(title)}");
        Assert.Contains(university!.Items, a => a.Id == announcement.Id);

        var students = await anonymous.GetFromJsonAsync<PagedResult<AnnouncementDto>>($"/api/announcements?source=Student&search={Uri.EscapeDataString(title)}");
        Assert.DoesNotContain(students!.Items, a => a.Id == announcement.Id);

        var overview = await anonymous.GetFromJsonAsync<AnnouncementOverviewDto>("/api/announcements/overview");
        var staffCount = 0;
        await _factory.WithDbAsync(async db => staffCount = await db.Announcements.CountAsync(a => a.Source != AnnouncementSource.Student));
        Assert.Equal(staffCount, overview!.University);
    }

    [Fact]
    public async Task StudentAnnouncement_StaysStudentSource()
    {
        var (student, _) = await LoginAsync(await _factory.CreateStudentAsync());
        using var client = student;

        using var created = await client.PostAsJsonAsync("/api/announcements", new CreateAnnouncementRequest
        {
            Title = "Açar dəsti tapılıb",
            Body = "II korpusun girişində açar dəsti tapılıb.",
            Category = AnnouncementCategory.LostFound,
            Official = true
        });
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        Assert.Equal(AnnouncementSource.Student, (await created.Content.ReadFromJsonAsync<AnnouncementDto>())!.Source);
    }
}
