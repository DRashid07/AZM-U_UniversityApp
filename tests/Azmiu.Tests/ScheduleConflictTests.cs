using System.Net;
using System.Net.Http.Json;
using System.Text;
using Azmiu.Api.Entities;
using Azmiu.Api.Schedule;
using Azmiu.Shared.Academic;
using Azmiu.Shared.Dtos.Academic;
using Azmiu.Shared.Dtos.Schedule;
using Azmiu.Shared.Enums;
using Microsoft.EntityFrameworkCore;

namespace Azmiu.Tests;

/// <summary>
/// Otaq və müəllim eyni vaxtda iki qrupda ola bilməz — axın mühazirəsi (eyni fənn, müəllim və otaq) istisnadır.
/// Yoxlama əl ilə əlavədə, Excel/CSV idxalında və köçürmədə eynidir.
/// </summary>
public class ScheduleConflictTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory;

    public ScheduleConflictTests(ApiFactory factory) => _factory = factory;

    private async Task<HttpClient> AdminAsync()
    {
        var auth = await _factory.LoginAsync(_factory.CreateClient(), ApiFactory.AdminEmail, ApiFactory.AdminPassword);
        return _factory.CreateClient(auth.AccessToken);
    }

    private static async Task<GroupDto> NewGroupAsync(HttpClient admin)
    {
        var faculties = await admin.GetFromJsonAsync<List<FacultyDto>>("/api/academic/faculties");
        using var created = await admin.PostAsJsonAsync("/api/academic/groups", new CreateGroupRequest
        {
            Code = $"TQ-{Random.Shared.Next(10000, 99999)}",
            Course = 2,
            FacultyId = faculties![0].Id
        });
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        return (await created.Content.ReadFromJsonAsync<GroupDto>())!;
    }

    private static string Unique(string prefix) => $"{prefix} {Guid.NewGuid().ToString("N")[..6]}";

    private static LessonUpsertRequest Lesson(int groupId, string subject, string? room = null, string? teacher = null, Guid? teacherId = null,
        int day = 6, int pair = 6, WeekType week = WeekType.Both) => new()
    {
        GroupId = groupId,
        DayOfWeek = day,
        PairNumber = pair,
        StartTime = SemesterCalendar.BellFor(pair).Start,
        EndTime = SemesterCalendar.BellFor(pair).End,
        Subject = subject,
        Room = room,
        Teacher = teacher,
        TeacherId = teacherId,
        LessonType = LessonType.Lecture,
        WeekType = week
    };

    private static async Task<(HttpStatusCode Status, string Body)> CreateAsync(HttpClient admin, LessonUpsertRequest request)
    {
        using var response = await admin.PostAsJsonAsync("/api/schedule/lessons", request);
        return (response.StatusCode, response.IsSuccessStatusCode ? string.Empty : await ApiError.ReadAsync(response));
    }

    [Fact]
    public async Task SameRoom_AtTheSameTime_InAnotherGroup_IsRejected()
    {
        using var admin = await AdminAsync();
        var (first, second) = (await NewGroupAsync(admin), await NewGroupAsync(admin));
        var room = Unique("VIII korpus");

        Assert.Equal(HttpStatusCode.OK, (await CreateAsync(admin, Lesson(first.Id, "Geodeziya", room, "dos. A"))).Status);

        // Yazılış fərqi (vergül, böyük hərf) eyni otaqdır.
        var (status, body) = await CreateAsync(admin, Lesson(second.Id, "Fizika", room.ToUpperInvariant().Replace(" ", ", "), "dos. B"));
        Assert.Equal(HttpStatusCode.BadRequest, status);
        Assert.Contains("otağı bu vaxt məşğuldur", body);
        Assert.Contains(first.Code, body);

        // Başqa həftədə (üst/alt) və ya başqa parada eyni otaq boşdur.
        using var upper = await admin.PostAsJsonAsync("/api/schedule/lessons", Lesson(first.Id, "Rəsm", Unique("otaq"), week: WeekType.Upper, pair: 5));
        Assert.Equal(HttpStatusCode.OK, upper.StatusCode);
        var roomUpper = (await upper.Content.ReadFromJsonAsync<LessonDto>())!.Room;
        Assert.Equal(HttpStatusCode.OK, (await CreateAsync(admin, Lesson(second.Id, "Kimya", roomUpper, week: WeekType.Lower, pair: 5))).Status);
        Assert.Equal(HttpStatusCode.OK, (await CreateAsync(admin, Lesson(second.Id, "Fizika", room, "dos. B", pair: 4))).Status);
    }

    [Fact]
    public async Task SameTeacher_InTwoRooms_IsRejected_ByAccountAndByName()
    {
        using var admin = await AdminAsync();
        var (first, second) = (await NewGroupAsync(admin), await NewGroupAsync(admin));
        var teacherId = await _factory.UserIdAsync(await _factory.CreateTeacherAsync());

        Assert.Equal(HttpStatusCode.OK, (await CreateAsync(admin, Lesson(first.Id, "Mexanika", Unique("A"), teacherId: teacherId))).Status);
        var (status, body) = await CreateAsync(admin, Lesson(second.Id, "Mexanika", Unique("B"), teacherId: teacherId));
        Assert.Equal(HttpStatusCode.BadRequest, status);
        Assert.Contains("bu vaxt başqa dərsdədir", body);

        // Hesabı olmayan müəllim adla tutuşdurulur.
        var name = Unique("prof. X.");
        Assert.Equal(HttpStatusCode.OK, (await CreateAsync(admin, Lesson(first.Id, "Tarix", Unique("C"), name, pair: 5))).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await CreateAsync(admin, Lesson(second.Id, "Tarix", Unique("D"), name, pair: 5))).Status);
    }

    [Fact]
    public async Task StreamLecture_SameSubjectTeacherAndRoom_IsAllowed()
    {
        using var admin = await AdminAsync();
        var groups = new[] { await NewGroupAsync(admin), await NewGroupAsync(admin), await NewGroupAsync(admin) };
        var room = Unique("Akt zalı");

        foreach (var group in groups)
            Assert.Equal(HttpStatusCode.OK, (await CreateAsync(admin, Lesson(group.Id, "Fəlsəfə", room, "prof. Axın", pair: 3))).Status);

        // Eyni otaqda eyni vaxtda başqa fənn isə toqquşmadır.
        var extra = await NewGroupAsync(admin);
        Assert.Equal(HttpStatusCode.BadRequest, (await CreateAsync(admin, Lesson(extra.Id, "Məntiq", room, "prof. Axın", pair: 3))).Status);
    }

    [Fact]
    public async Task Import_ReportsRoomClashes_InFileAndWithDatabase()
    {
        using var admin = await AdminAsync();
        var (a, b, c) = (await NewGroupAsync(admin), await NewGroupAsync(admin), await NewGroupAsync(admin));
        var busy = Unique("IX korpus");
        var shared = Unique("X korpus");
        Assert.Equal(HttpStatusCode.OK, (await CreateAsync(admin, Lesson(a.Id, "Hidravlika", busy, "dos. Su", day: 5, pair: 6))).Status);

        var file = Encoding.UTF8.GetBytes($"""
            Qrup;Gün;Para;Fənn;Müəllim;Otaq
            {b.Code};Cümə;6;Statistika;dos. S;{busy}
            {b.Code};Şənbə;2;Dizayn;dos. D;{shared}
            {c.Code};Şənbə;2;Rəsm;dos. R;{shared}
            """.Replace("\n", "\r\n"));

        var result = await ImportAsync(admin, file, ImportMode.Merge, apply: false);

        Assert.Equal(2, result.Errors.Count);
        Assert.Contains(result.Errors, e => e.Row == 2 && e.Message.Contains("məşğuldur") && e.Message.Contains(a.Code));
        Assert.Contains(result.Errors, e => e.Row == 4 && e.Message.Contains("faylda 3. sətir"));
    }

    [Fact]
    public async Task Import_CreatesMissingGroups_FromFacultyAndCourseColumns()
    {
        using var admin = await AdminAsync();
        var code = $"YQ-{Random.Shared.Next(10000, 99999)}";
        var file = Encoding.UTF8.GetBytes($"""
            Qrup;Gün;Para;Fənn;Otaq;Fakültə;Kurs
            {code};1;1;Ali riyaziyyat;{Unique("XI korpus")};memarlıq;2-ci kurs
            {code};2;1;Fizika;{Unique("XI korpus")};;
            """.Replace("\n", "\r\n"));

        var check = await ImportAsync(admin, file, ImportMode.Merge, apply: false);
        Assert.Empty(check.Errors);
        Assert.Equal(new[] { code }, check.NewGroups);

        var applied = await ImportAsync(admin, file, ImportMode.Merge, apply: true);
        Assert.True(applied.Applied);

        // Fakültə siyahısı keşdən yox, yenilənmiş gəlir — qrup qeydiyyatda dərhal görünür.
        using var anonymous = _factory.CreateClient();
        var faculties = await anonymous.GetFromJsonAsync<List<FacultyDto>>("/api/academic/faculties");
        var group = faculties!.SelectMany(f => f.Groups).Single(g => g.Code == code);
        Assert.Equal(2, group.Course);
        Assert.Equal("Memarlıq fakültəsi", group.FacultyName);
        Assert.Equal(2, group.LessonCount);

        var unknown = Encoding.UTF8.GetBytes($"Qrup;Gün;Para;Fənn;Fakültə;Kurs\r\nZZ-{Random.Shared.Next(1000, 9999)};1;1;Fənn;Olmayan fakültə;1\r\n");
        var failed = await ImportAsync(admin, unknown, ImportMode.Merge, apply: false);
        Assert.Contains("fakültəsi tapılmadı", failed.Errors.Single().Message);
    }

    [Fact]
    public async Task Copy_IsAStream_ButStopsOnAClashLeftInOldData()
    {
        using var admin = await AdminAsync();
        var (source, target, later, other) = (await NewGroupAsync(admin), await NewGroupAsync(admin), await NewGroupAsync(admin), await NewGroupAsync(admin));
        var room = Unique("XII korpus");
        Assert.Equal(HttpStatusCode.OK, (await CreateAsync(admin, Lesson(source.Id, "Seminar A", room, "dos. K", day: 4, pair: 6))).Status);

        // Köçürülən dərs mənbədəki ilə eynidir — eyni otaq və müəllim axın sayılır.
        using (var copied = await admin.PostAsJsonAsync("/api/schedule/copy", new CopyScheduleRequest { SourceGroupId = source.Id, TargetGroupIds = { target.Id } }))
            Assert.Equal(HttpStatusCode.OK, copied.StatusCode);

        // Yoxlamadan əvvəl yazılmış köhnə dərs: eyni otaqda, eyni vaxtda başqa fənn.
        await _factory.WithDbAsync(async db =>
        {
            db.Lessons.Add(new Azmiu.Api.Entities.Lesson
            {
                GroupId = other.Id, DayOfWeek = 4, PairNumber = 6,
                StartTime = SemesterCalendar.BellFor(6).Start, EndTime = SemesterCalendar.BellFor(6).End,
                Subject = "Köhnə dərs", Teacher = "dos. Z", Room = room, LessonType = LessonType.Seminar, WeekType = WeekType.Both
            });
            await db.SaveChangesAsync();
        });

        using var blocked = await admin.PostAsJsonAsync("/api/schedule/copy", new CopyScheduleRequest { SourceGroupId = source.Id, TargetGroupIds = { later.Id } });
        Assert.Equal(HttpStatusCode.BadRequest, blocked.StatusCode);
        Assert.Contains("məşğuldur", await ApiError.ReadAsync(blocked));
        await _factory.WithDbAsync(async db => Assert.False(await db.Lessons.AnyAsync(l => l.GroupId == later.Id)));
    }

    [Fact]
    public async Task ConflictsEndpoint_ListsClashesEnteredBeforeTheCheck()
    {
        using var admin = await AdminAsync();
        var (first, second) = (await NewGroupAsync(admin), await NewGroupAsync(admin));
        var room = Unique("Köhnə otaq");

        // Yoxlamadan əvvəl daxil edilmiş məlumat kimi — birbaşa bazaya.
        await _factory.WithDbAsync(async db =>
        {
            foreach (var (groupId, subject) in new[] { (first.Id, "Köhnə A"), (second.Id, "Köhnə B") })
            {
                db.Lessons.Add(new Azmiu.Api.Entities.Lesson
                {
                    GroupId = groupId, DayOfWeek = 2, PairNumber = 6,
                    StartTime = SemesterCalendar.BellFor(6).Start, EndTime = SemesterCalendar.BellFor(6).End,
                    Subject = subject, Room = room, LessonType = LessonType.Seminar, WeekType = WeekType.Both
                });
            }
            await db.SaveChangesAsync();
        });

        var conflicts = await admin.GetFromJsonAsync<List<ScheduleConflictDto>>("/api/schedule/conflicts");
        var conflict = Assert.Single(conflicts!, c => c.Subject == room);
        Assert.Equal("room", conflict.Kind);
        Assert.Contains(new[] { first.Id, second.Id }, id => id == conflict.FirstGroupId);

        using var anonymous = _factory.CreateClient();
        using var denied = await anonymous.GetAsync("/api/schedule/conflicts");
        Assert.Equal(HttpStatusCode.Unauthorized, denied.StatusCode);
    }

    [Fact]
    public void Normalize_TreatsSpellingVariantsOfRoomsAsOne()
    {
        Assert.Equal(LessonConflicts.Normalize("III korpus, 214"), LessonConflicts.Normalize("  iii KORPUS 214 "));
        Assert.Equal(LessonConflicts.Normalize("İnşaat zalı"), LessonConflicts.Normalize("inşaat   zalı"));
        Assert.Equal(string.Empty, LessonConflicts.Normalize(" , "));
    }

    private static async Task<ScheduleImportResultDto> ImportAsync(HttpClient admin, byte[] file, ImportMode mode, bool apply)
    {
        var form = new MultipartFormDataContent
        {
            { new ByteArrayContent(file), "file", "cedvel.csv" },
            { new StringContent(mode.ToString()), "mode" },
            { new StringContent(apply ? "true" : "false"), "apply" }
        };
        using var response = await admin.PostAsync("/api/schedule/import", form);
        Assert.True(response.IsSuccessStatusCode, $"{(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        return (await response.Content.ReadFromJsonAsync<ScheduleImportResultDto>())!;
    }
}
