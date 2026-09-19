using System.Net;
using System.Net.Http.Json;
using System.Text;
using Azmiu.Shared.Dtos.Academic;
using Azmiu.Shared.Dtos.Schedule;
using Azmiu.Shared.Enums;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;

namespace Azmiu.Tests;

/// <summary>
/// Cədvəlin toplu idxalı (Excel və CSV), ixracı və qruplar arası köçürülməsi. Xəta olan fayldan heç nə yazılmır.
/// </summary>
public class ScheduleTransferTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory;

    public ScheduleTransferTests(ApiFactory factory) => _factory = factory;

    private async Task<HttpClient> AdminAsync()
    {
        var auth = await _factory.LoginAsync(_factory.CreateClient(), ApiFactory.AdminEmail, ApiFactory.AdminPassword);
        return _factory.CreateClient(auth.AccessToken);
    }

    private static async Task<GroupDto> NewGroupAsync(HttpClient admin, string prefix)
    {
        var faculties = await admin.GetFromJsonAsync<List<FacultyDto>>("/api/academic/faculties");
        using var created = await admin.PostAsJsonAsync("/api/academic/groups", new CreateGroupRequest
        {
            Code = $"{prefix}-{Random.Shared.Next(10000, 99999)}",
            Course = 1,
            FacultyId = faculties![0].Id
        });
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        return (await created.Content.ReadFromJsonAsync<GroupDto>())!;
    }

    private static async Task<ScheduleImportResultDto> ImportAsync(HttpClient admin, byte[] file, string name, ImportMode mode, bool apply)
    {
        var form = new MultipartFormDataContent
        {
            { new ByteArrayContent(file), "file", name },
            { new StringContent(mode.ToString()), "mode" },
            { new StringContent(apply ? "true" : "false"), "apply" }
        };
        using var response = await admin.PostAsync("/api/schedule/import", form);
        Assert.True(response.IsSuccessStatusCode, $"{(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        return (await response.Content.ReadFromJsonAsync<ScheduleImportResultDto>())!;
    }

    private static byte[] Csv(string text) => Encoding.UTF8.GetBytes(text.Replace("\n", "\r\n"));

    private async Task<List<LessonDto>> LessonsAsync(int groupId)
    {
        using var client = _factory.CreateClient();
        return (await client.GetFromJsonAsync<GroupScheduleDto>($"/api/schedule/groups/{groupId}"))!.Lessons;
    }

    [Fact]
    public async Task Csv_WithAzerbaijaniWords_IsCheckedFirst_ThenApplied()
    {
        using var admin = await AdminAsync();
        var group = await NewGroupAsync(admin, "CSV");
        var teacher = await _factory.CreateTeacherAsync();

        var file = Csv($"""
            Qrup;Gün;Para;Başlayır;Bitir;Fənn;Növ;Həftə;Müəllim;Müəllim e-poçtu;Otaq
            {group.Code.ToLowerInvariant()};Bazar ertəsi;1;;;Ali riyaziyyat;Mühazirə;Hər həftə;;{teacher};III korpus, 101
            {group.Code};Ç.a.;2-ci para;10:05;11:25;"Fizika; laboratoriya";lab;Üst;dos. N. Əliyeva;;"III korpus, lab. 4"
            {group.Code};cersenbe;3;;;Tarix;Məşğələ;alt;;;
            """);

        var check = await ImportAsync(admin, file, "cedvel.csv", ImportMode.Merge, apply: false);
        Assert.False(check.Applied);
        Assert.Empty(check.Errors);
        Assert.Equal(3, check.Created);
        Assert.Empty(await LessonsAsync(group.Id));

        var applied = await ImportAsync(admin, file, "cedvel.csv", ImportMode.Merge, apply: true);
        Assert.True(applied.Applied);

        var lessons = await LessonsAsync(group.Id);
        Assert.Equal(3, lessons.Count);

        var math = lessons.Single(l => l.Subject == "Ali riyaziyyat");
        Assert.Equal((1, 1, LessonType.Lecture, WeekType.Both), (math.DayOfWeek, math.PairNumber, math.LessonType, math.WeekType));
        Assert.Equal(new TimeOnly(8, 30), math.StartTime);
        Assert.Equal(await _factory.UserIdAsync(teacher), math.TeacherId);
        Assert.Equal("Test Müəllim", math.Teacher);

        var lab = lessons.Single(l => l.Subject == "Fizika; laboratoriya");
        Assert.Equal((2, 2, LessonType.Laboratory, WeekType.Upper, "III korpus, lab. 4"), (lab.DayOfWeek, lab.PairNumber, lab.LessonType, lab.WeekType, lab.Room));
        Assert.Equal((3, WeekType.Lower), (lessons.Single(l => l.Subject == "Tarix").DayOfWeek, lessons.Single(l => l.Subject == "Tarix").WeekType));

        // Eyni faylı ikinci dəfə «əlavə et» rejimində yükləmək toqquşmadır; «əvəz et» isə keçir.
        var again = await ImportAsync(admin, file, "cedvel.csv", ImportMode.Merge, apply: true);
        Assert.False(again.Applied);
        Assert.Equal(3, again.Errors.Count);

        var replaced = await ImportAsync(admin, file, "cedvel.csv", ImportMode.ReplaceGroups, apply: true);
        Assert.True(replaced.Applied);
        Assert.Equal(3, replaced.Removed);
        Assert.Equal(3, (await LessonsAsync(group.Id)).Count);
    }

    [Fact]
    public async Task InvalidRows_AreReportedByNumber_AndNothingIsWritten()
    {
        using var admin = await AdminAsync();
        var group = await NewGroupAsync(admin, "ERR");

        var file = Csv($"""
            Qrup,Gün,Para,Fənn,Həftə
            {group.Code},1,1,Riyaziyyat,
            YOXDUR-1,1,2,Fizika,
            {group.Code},Bazar,3,Kimya,
            {group.Code},2,9,Tarix,
            {group.Code},1,1,Təkrar,üst
            {group.Code},3,1,,
            """);

        var result = await ImportAsync(admin, file, "sehv.csv", ImportMode.Merge, apply: true);
        Assert.False(result.Applied);
        Assert.Equal(new[] { 3, 4, 5, 6, 7 }, result.Errors.Select(e => e.Row).OrderBy(r => r));
        Assert.Contains(result.Errors, e => e.Row == 3 && e.Message.Contains("YOXDUR-1"));
        Assert.Contains(result.Errors, e => e.Row == 6 && e.Message.Contains("2-ci sətrindəki"));
        Assert.Empty(await LessonsAsync(group.Id));
    }

    [Fact]
    public async Task Import_RejectsMissingColumnsAndWrongEncoding()
    {
        using var admin = await AdminAsync();

        async Task<string> ErrorAsync(byte[] bytes, string name)
        {
            var form = new MultipartFormDataContent
            {
                { new ByteArrayContent(bytes), "file", name },
                { new StringContent("Merge"), "mode" },
                { new StringContent("false"), "apply" }
            };
            using var response = await admin.PostAsync("/api/schedule/import", form);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            return await ApiError.ReadAsync(response);
        }

        Assert.Contains("«Para»", await ErrorAsync(Csv("Qrup;Gün;Fənn\nİT-26-1;1;Fizika"), "az.csv"));
        // Windows-1254 (ANSI) CSV — ə yoxdur, Ş/ç baytları UTF-8 deyil.
        Assert.Contains("UTF-8", await ErrorAsync(new byte[] { 0x51, 0x72, 0x75, 0x70, 0x3B, 0xDE, 0x3B, 0xE7, 0x0D, 0x0A }, "ansi.csv"));
        Assert.Contains(".xls", await ErrorAsync(new byte[] { 0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1, 0, 0 }, "kohne.xls"));
    }

    [Fact]
    public async Task Export_IsAValidImportFile()
    {
        using var admin = await AdminAsync();
        using var client = _factory.CreateClient();
        var source = (await client.GetFromJsonAsync<List<FacultyDto>>("/api/academic/faculties"))!.SelectMany(f => f.Groups).First(g => g.LessonCount > 0);

        using var exported = await admin.GetAsync($"/api/schedule/export?groupId={source.Id}");
        Assert.Equal(HttpStatusCode.OK, exported.StatusCode);
        Assert.EndsWith(".xlsx", exported.Content.Headers.ContentDisposition!.FileNameStar ?? exported.Content.Headers.ContentDisposition.FileName!.Trim('"'));
        var bytes = await exported.Content.ReadAsByteArrayAsync();

        using (var workbook = new XLWorkbook(new MemoryStream(bytes)))
        {
            var sheet = workbook.Worksheet("Cədvəl");
            Assert.Equal("Qrup", sheet.Cell(1, 1).GetString());
            Assert.Equal(source.Code, sheet.Cell(2, 1).GetString());
            Assert.True(workbook.Worksheets.Contains("İzah"));
        }

        // Öz faylını «əvəz et» ilə geri yükləmək cədvəli dəyişmir.
        var before = await LessonsAsync(source.Id);
        var roundTrip = await ImportAsync(admin, bytes, "export.xlsx", ImportMode.ReplaceGroups, apply: true);
        Assert.True(roundTrip.Applied, string.Join("; ", roundTrip.Errors.Select(e => $"{e.Row}: {e.Message}")));
        Assert.Equal(source.LessonCount, roundTrip.Created);

        var after = await LessonsAsync(source.Id);
        Assert.Equal(
            before.Select(l => (l.DayOfWeek, l.PairNumber, l.WeekType, l.Subject, l.Teacher, l.TeacherId, l.Room, l.StartTime, l.LessonType)).OrderBy(x => x),
            after.Select(l => (l.DayOfWeek, l.PairNumber, l.WeekType, l.Subject, l.Teacher, l.TeacherId, l.Room, l.StartTime, l.LessonType)).OrderBy(x => x));

        using var csv = await admin.GetAsync($"/api/schedule/export?groupId={source.Id}&format=csv");
        var text = Encoding.UTF8.GetString(await csv.Content.ReadAsByteArrayAsync());
        Assert.StartsWith("﻿Qrup;Gün;Para", text);
    }

    [Fact]
    public async Task Copy_RefusesClashesUnlessReplacing()
    {
        using var admin = await AdminAsync();
        using var client = _factory.CreateClient();
        var source = (await client.GetFromJsonAsync<List<FacultyDto>>("/api/academic/faculties"))!.SelectMany(f => f.Groups).First(g => g.LessonCount > 0);
        var target = await NewGroupAsync(admin, "KÖÇ");

        using (var first = await admin.PostAsJsonAsync("/api/schedule/copy", new CopyScheduleRequest { SourceGroupId = source.Id, TargetGroupIds = { target.Id } }))
            Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(source.LessonCount, (await LessonsAsync(target.Id)).Count);

        using (var clash = await admin.PostAsJsonAsync("/api/schedule/copy", new CopyScheduleRequest { SourceGroupId = source.Id, TargetGroupIds = { target.Id } }))
        {
            Assert.Equal(HttpStatusCode.BadRequest, clash.StatusCode);
            Assert.Contains(target.Code, await ApiError.ReadAsync(clash));
        }

        using (var replaced = await admin.PostAsJsonAsync("/api/schedule/copy", new CopyScheduleRequest { SourceGroupId = source.Id, TargetGroupIds = { target.Id }, Replace = true }))
        {
            var result = (await replaced.Content.ReadFromJsonAsync<CopyScheduleResultDto>())!;
            Assert.Equal(source.LessonCount, result.Removed);
            Assert.Equal(source.LessonCount, result.Copied);
        }

        using var toItself = await admin.PostAsJsonAsync("/api/schedule/copy", new CopyScheduleRequest { SourceGroupId = source.Id, TargetGroupIds = { source.Id } });
        Assert.Equal(HttpStatusCode.BadRequest, toItself.StatusCode);
    }

    /// <summary>Əl ilə yazılan «it-…» mövcud «İT-…» qrupudur — «Fakültə» dolu olsa da ikinci (nöqtəsiz I-li) qrup yaranmır.</summary>
    [Fact]
    public async Task Import_MatchesGroupCodeRegardlessOfDottedI_InsteadOfCreatingADuplicate()
    {
        using var admin = await AdminAsync();
        var group = await NewGroupAsync(admin, "İT");
        var faculty = (await admin.GetFromJsonAsync<List<FacultyDto>>("/api/academic/faculties"))![0];
        Assert.StartsWith("İT-", group.Code);

        var result = await ImportAsync(admin, Csv($"""
            Qrup;Gün;Para;Fənn;Fakültə;Kurs
            it{group.Code[2..]};1;1;Kiçik hərflə yazılmış qrup;{faculty.Name};1
            """), "kicik.csv", ImportMode.Merge, apply: true);

        Assert.Empty(result.Errors);
        Assert.Empty(result.NewGroups);
        Assert.Equal(new[] { group.Code }, result.Groups);
        Assert.Contains(await LessonsAsync(group.Id), l => l.Subject == "Kiçik hərflə yazılmış qrup");
    }
}
