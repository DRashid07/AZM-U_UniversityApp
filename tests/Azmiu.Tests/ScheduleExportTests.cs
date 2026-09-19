using System.Net;
using System.Net.Http.Json;
using System.Text;
using Azmiu.Api.Schedule;
using Azmiu.Shared.Dtos.Academic;
using Azmiu.Shared.Dtos.Schedule;
using Azmiu.Shared.Enums;

namespace Azmiu.Tests;

/// <summary>
/// Cədvəlin ixracı: telefon təqvimi üçün iCalendar (üst/alt həftə iki həftədən bir, bayramlar çıxarılır) və
/// çap üçün PDF.
/// </summary>
public class ScheduleExportTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory;

    public ScheduleExportTests(ApiFactory factory) => _factory = factory;

    private async Task<GroupDto> DemoGroupAsync()
    {
        using var client = _factory.CreateClient();
        var faculties = await client.GetFromJsonAsync<List<FacultyDto>>("/api/academic/faculties");
        return faculties!.SelectMany(f => f.Groups).Single(g => g.Code == "İT-26-1");
    }

    /// <summary>Qatlanmış (75 baytlıq) sətirləri birləşdirir — RFC 5545 §3.1.</summary>
    private static List<string> Unfold(string ics) =>
        ics.Replace("\r\n ", string.Empty).Split("\r\n", StringSplitOptions.RemoveEmptyEntries).ToList();

    [Fact]
    public async Task GroupCalendar_RepeatsLessons_ByWeekType_AndSkipsHolidays()
    {
        var group = await DemoGroupAsync();
        using var client = _factory.CreateClient();
        var schedule = await client.GetFromJsonAsync<GroupScheduleDto>($"/api/schedule/groups/{group.Id}");

        using var response = await client.GetAsync($"/api/schedule/groups/{group.Id}/ical");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/calendar", response.Content.Headers.ContentType!.MediaType);
        Assert.Equal("cedvel-it-26-1.ics", response.Content.Headers.ContentDisposition!.FileNameStar ?? response.Content.Headers.ContentDisposition.FileName);

        var ics = await response.Content.ReadAsStringAsync();
        Assert.StartsWith("BEGIN:VCALENDAR\r\n", ics);
        Assert.All(ics.Split("\r\n"), line => Assert.True(Encoding.UTF8.GetByteCount(line) <= 75, line));

        var lines = Unfold(ics);
        Assert.Contains("X-WR-CALNAME:AZMİU · İT-26-1", lines);
        Assert.Contains("X-WR-TIMEZONE:Asia/Baku", lines);

        // Hər dərs bir təkrarlanan hadisədir; demo bayramı (8–9 noyabr) ayrıca bütün günlük hadisədir.
        var events = lines.Count(l => l == "BEGIN:VEVENT");
        Assert.Equal(schedule!.Lessons.Count + 1, events);
        Assert.Contains("SUMMARY:Bayram: Zəfər Günü və Dövlət Bayrağı Günü", lines);
        Assert.Contains("DTEND;VALUE=DATE:20261110", lines);

        var weekly = schedule.Lessons.Count(l => l.WeekType == WeekType.Both);
        var alternating = schedule.Lessons.Count - weekly;
        Assert.Equal(weekly, lines.Count(l => l.StartsWith("RRULE:FREQ=WEEKLY;INTERVAL=1;UNTIL=20261226T")));
        Assert.Equal(alternating, lines.Count(l => l.StartsWith("RRULE:FREQ=WEEKLY;INTERVAL=2;UNTIL=20261226T")));

        // Bazar ertəsi hər həftə keçirilən dərs 9 noyabr bayramında olmur.
        var mondayWeekly = schedule.Lessons.First(l => l.DayOfWeek == 1 && l.WeekType == WeekType.Both);
        Assert.Contains($"EXDATE;TZID=Asia/Baku:20261109T{mondayWeekly.StartTime:HHmm}00", lines);
    }

    [Fact]
    public void FirstOccurrence_FollowsTheUpperAndLowerWeeks()
    {
        // Semestr çərşənbə axşamı (15.09.2026) üst həftə ilə başlayır.
        var semester = new SemesterSettingsDto { StartDate = new DateOnly(2026, 9, 15), EndDate = new DateOnly(2026, 12, 26), FirstWeek = WeekType.Upper };
        LessonDto Lesson(int day, WeekType week) => new() { DayOfWeek = day, WeekType = week };

        Assert.Equal(new DateOnly(2026, 9, 21), ScheduleCalendarWriter.FirstOccurrence(Lesson(1, WeekType.Both), semester));
        Assert.Equal(new DateOnly(2026, 9, 28), ScheduleCalendarWriter.FirstOccurrence(Lesson(1, WeekType.Upper), semester));
        Assert.Equal(new DateOnly(2026, 9, 21), ScheduleCalendarWriter.FirstOccurrence(Lesson(1, WeekType.Lower), semester));
        Assert.Equal(new DateOnly(2026, 9, 15), ScheduleCalendarWriter.FirstOccurrence(Lesson(2, WeekType.Upper), semester));
        Assert.Equal(new DateOnly(2026, 9, 22), ScheduleCalendarWriter.FirstOccurrence(Lesson(2, WeekType.Lower), semester));
    }

    [Fact]
    public void Fold_NeverSplitsAnAzerbaijaniLetter_AndEscapesText()
    {
        var line = "SUMMARY:" + new string('ə', 80);
        var folded = ScheduleCalendarWriter.Fold(line);

        Assert.All(folded.Split("\r\n"), part => Assert.True(Encoding.UTF8.GetByteCount(part) <= 75));
        Assert.Equal(line, folded.Replace("\r\n ", string.Empty));
        Assert.Equal("a\\, b\\; c\\\\ d\\ne", ScheduleCalendarWriter.Escape("a, b; c\\ d\ne"));
    }

    [Fact]
    public async Task GroupPdf_IsAnA4Document_ForBothWeeksOrOne()
    {
        var group = await DemoGroupAsync();
        using var client = _factory.CreateClient();

        using var both = await client.GetAsync($"/api/schedule/groups/{group.Id}/pdf");
        Assert.Equal(HttpStatusCode.OK, both.StatusCode);
        Assert.Equal("application/pdf", both.Content.Headers.ContentType!.MediaType);
        var bytes = await both.Content.ReadAsByteArrayAsync();
        Assert.Equal("%PDF-", Encoding.ASCII.GetString(bytes, 0, 5));
        Assert.True(bytes.Length > 5000);

        using var upper = await client.GetAsync($"/api/schedule/groups/{group.Id}/pdf?week=ust");
        Assert.Equal(HttpStatusCode.OK, upper.StatusCode);
        Assert.Contains("-ust.pdf", upper.Content.Headers.ContentDisposition!.FileNameStar ?? upper.Content.Headers.ContentDisposition.FileName);

        using var missing = await client.GetAsync("/api/schedule/groups/999999/pdf");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        using var missingCalendar = await client.GetAsync("/api/schedule/groups/999999/ical");
        Assert.Equal(HttpStatusCode.NotFound, missingCalendar.StatusCode);
    }

    [Fact]
    public async Task TeacherExports_AreOnlyForTheTeacher()
    {
        using var anonymous = _factory.CreateClient();
        using (var denied = await anonymous.GetAsync("/api/schedule/mine/ical"))
            Assert.Equal(HttpStatusCode.Unauthorized, denied.StatusCode);

        var auth = await _factory.LoginAsync(_factory.CreateClient(), await _factory.CreateTeacherAsync());
        using var teacher = _factory.CreateClient(auth.AccessToken);

        using var calendar = await teacher.GetAsync("/api/schedule/mine/ical");
        Assert.Equal(HttpStatusCode.OK, calendar.StatusCode);
        Assert.Contains("X-WR-CALNAME:AZMİU · Test Müəllim", Unfold(await calendar.Content.ReadAsStringAsync()));

        using var pdf = await teacher.GetAsync("/api/schedule/mine/pdf?week=alt");
        Assert.Equal(HttpStatusCode.OK, pdf.StatusCode);
        Assert.Equal("application/pdf", pdf.Content.Headers.ContentType!.MediaType);
    }
}
