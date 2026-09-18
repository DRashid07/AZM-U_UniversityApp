using System.Net;
using System.Net.Http.Json;
using Azmiu.Shared.Academic;
using Azmiu.Shared.Dtos.Schedule;
using Azmiu.Shared.Enums;

namespace Azmiu.Tests;

/// <summary>
/// Semestrin sonu, imtahan sessiyası və bayram günləri: həftə məlumatı dövrü düz göstərməlidir ki, yayda
/// «Semestrin 40-cı həftəsi», bayramda isə «bu günün dərsləri» çıxmasın.
/// </summary>
public class AcademicCalendarTests : IClassFixture<ApiFactory>
{
    private static readonly DateOnly Start = new(2026, 9, 15);
    private static readonly DateOnly End = new(2026, 12, 26);
    private static readonly DateOnly ExamStart = new(2027, 1, 4);
    private static readonly DateOnly ExamEnd = new(2027, 1, 30);

    private readonly ApiFactory _factory;

    public AcademicCalendarTests(ApiFactory factory) => _factory = factory;

    private async Task<HttpClient> AdminClientAsync()
    {
        var admin = await _factory.LoginAsync(_factory.CreateClient(), ApiFactory.AdminEmail, ApiFactory.AdminPassword);
        return _factory.CreateClient(admin.AccessToken);
    }

    private static SemesterSettingsDto Semester(DateOnly? end = null, DateOnly? examStart = null, DateOnly? examEnd = null) => new()
    {
        Title = "Sınaq semestri",
        StartDate = Start,
        EndDate = end ?? End,
        FirstWeek = WeekType.Upper,
        ExamStartDate = examStart,
        ExamEndDate = examEnd
    };

    private async Task<WeekInfoDto> WeekAsync(DateOnly date)
    {
        using var client = _factory.CreateClient();
        return (await client.GetFromJsonAsync<WeekInfoDto>($"/api/schedule/week?date={date:yyyy-MM-dd}"))!;
    }

    [Theory]
    [InlineData("2026-09-14", SemesterPhase.BeforeStart)]
    [InlineData("2026-09-15", SemesterPhase.Teaching)]
    [InlineData("2026-12-26", SemesterPhase.Teaching)]
    [InlineData("2026-12-30", SemesterPhase.Break)]
    [InlineData("2027-01-04", SemesterPhase.Exams)]
    [InlineData("2027-01-30", SemesterPhase.Exams)]
    [InlineData("2027-02-10", SemesterPhase.Break)]
    public void PhaseOn_FollowsTeachingExamsAndBreak(string date, SemesterPhase expected) =>
        Assert.Equal(expected, SemesterCalendar.PhaseOn(DateOnly.Parse(date), Start, End, ExamStart, ExamEnd));

    /// <summary>Son gün saxlanılmayıbsa (köhnə baza) semestr 15 həftədir: son gün 15-ci həftənin şənbəsi.</summary>
    [Fact]
    public void DefaultEnd_IsSaturdayOfFifteenthWeek() =>
        Assert.Equal(new DateOnly(2026, 12, 26), SemesterCalendar.DefaultEnd(Start));

    [Fact]
    public async Task WeekInfo_ReportsPhaseAndSemesterBounds()
    {
        using var admin = await AdminClientAsync();
        using (var saved = await admin.PutAsJsonAsync("/api/academic/semester", Semester(examStart: ExamStart, examEnd: ExamEnd)))
            Assert.Equal(HttpStatusCode.OK, saved.StatusCode);

        var teaching = await WeekAsync(new DateOnly(2026, 10, 7));
        Assert.Equal(SemesterPhase.Teaching, teaching.Phase);
        Assert.Equal(End, teaching.SemesterEnd);
        Assert.Equal(15, teaching.TotalWeeks);
        Assert.Equal(4, teaching.WeekNumber);

        var exams = await WeekAsync(new DateOnly(2027, 1, 12));
        Assert.Equal(SemesterPhase.Exams, exams.Phase);
        Assert.Equal(ExamStart, exams.ExamStart);
        Assert.Equal(ExamEnd, exams.ExamEnd);

        Assert.Equal(SemesterPhase.Break, (await WeekAsync(new DateOnly(2027, 7, 1))).Phase);
        Assert.Equal(SemesterPhase.BeforeStart, (await WeekAsync(new DateOnly(2026, 9, 1))).Phase);
    }

    [Fact]
    public async Task SemesterUpdate_RejectsInconsistentDates()
    {
        using var admin = await AdminClientAsync();

        // Son gün başlanğıcdan əvvəl, sessiya dərslərin içində, sessiyanın yalnız bir tarixi.
        foreach (var invalid in new[]
                 {
                     Semester(end: Start.AddDays(-1)),
                     Semester(examStart: End.AddDays(-3), examEnd: ExamEnd),
                     Semester(examStart: ExamStart),
                     Semester(end: Start.AddDays(7 * 40))
                 })
        {
            using var response = await admin.PutAsJsonAsync("/api/academic/semester", invalid);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }
    }

    [Fact]
    public async Task Holidays_AppearInWeekInfo_AndCanBeRemoved()
    {
        using var admin = await AdminClientAsync();
        using (var saved = await admin.PutAsJsonAsync("/api/academic/semester", Semester()))
            Assert.Equal(HttpStatusCode.OK, saved.StatusCode);

        // Demo məlumatda 8–9 noyabr artıq var — test öz qeydini başqa tarixə yazır.
        var request = new CreateHolidayRequest { Name = "Sınaq bayramı", StartDate = new DateOnly(2026, 10, 15), EndDate = new DateOnly(2026, 10, 16) };
        using var created = await admin.PostAsJsonAsync("/api/academic/holidays", request);
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        var holiday = (await created.Content.ReadFromJsonAsync<HolidayDto>())!;

        // Həftə məlumatı bu və gələn həftənin bayramlarını daşıyır — cədvəl hər ikisinin tarixini göstərir.
        var sameWeek = await WeekAsync(new DateOnly(2026, 10, 13));
        Assert.Contains(sameWeek.Holidays, h => h.Id == holiday.Id);
        var weekBefore = await WeekAsync(new DateOnly(2026, 10, 7));
        Assert.Contains(weekBefore.Holidays, h => h.Id == holiday.Id);
        Assert.DoesNotContain((await WeekAsync(new DateOnly(2026, 9, 28))).Holidays, h => h.Id == holiday.Id);

        var onHoliday = await WeekAsync(new DateOnly(2026, 10, 15));
        Assert.Equal(SemesterPhase.Teaching, onHoliday.Phase);
        Assert.False(SemesterCalendar.IsTeachingDay(onHoliday, onHoliday.Date));
        Assert.True(SemesterCalendar.IsTeachingDay(onHoliday, new DateOnly(2026, 10, 14)));

        using (var overlap = await admin.PostAsJsonAsync("/api/academic/holidays",
                   new CreateHolidayRequest { Name = "Təkrar", StartDate = new DateOnly(2026, 10, 16) }))
        {
            Assert.Equal(HttpStatusCode.BadRequest, overlap.StatusCode);
            Assert.Contains("Sınaq bayramı", await ApiError.ReadAsync(overlap));
        }

        using (var deleted = await admin.DeleteAsync($"/api/academic/holidays/{holiday.Id}"))
            Assert.Equal(HttpStatusCode.OK, deleted.StatusCode);

        Assert.DoesNotContain((await WeekAsync(new DateOnly(2026, 10, 15))).Holidays, h => h.Id == holiday.Id);
    }

    [Fact]
    public async Task Holidays_RejectReversedRange_AndNonAdmins()
    {
        using var admin = await AdminClientAsync();
        using (var reversed = await admin.PostAsJsonAsync("/api/academic/holidays",
                   new CreateHolidayRequest { Name = "Tərs", StartDate = new DateOnly(2026, 11, 20), EndDate = new DateOnly(2026, 11, 18) }))
            Assert.Equal(HttpStatusCode.BadRequest, reversed.StatusCode);

        var student = await _factory.LoginAsync(_factory.CreateClient(), await _factory.CreateStudentAsync());
        using var client = _factory.CreateClient(student.AccessToken);
        using var forbidden = await client.PostAsJsonAsync("/api/academic/holidays",
            new CreateHolidayRequest { Name = "Tələbə bayramı", StartDate = new DateOnly(2026, 12, 1) });
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
    }
}
