using System.Globalization;
using System.Text;
using Azmiu.Api.Academic;
using Azmiu.Shared;
using Azmiu.Shared.Academic;
using Azmiu.Shared.Enums;

namespace Azmiu.Api.Schedule;

/// <summary>Cədvəlin tələbə və müəllim üçün ixracı: telefon təqviminə (.ics) və çap üçün PDF.</summary>
public interface IScheduleDocuments
{
    Task<ScheduleExport?> GroupCalendarAsync(int groupId, CancellationToken ct = default);
    Task<ScheduleExport?> TeacherCalendarAsync(Guid teacherId, CancellationToken ct = default);
    Task<ScheduleExport?> GroupPdfAsync(int groupId, WeekType week, CancellationToken ct = default);
    Task<ScheduleExport?> TeacherPdfAsync(Guid teacherId, WeekType week, CancellationToken ct = default);
}

public class ScheduleDocuments : IScheduleDocuments
{
    private const string CalendarType = "text/calendar; charset=utf-8";
    private const string PdfType = "application/pdf";

    private static readonly CultureInfo Az = CultureInfo.GetCultureInfo("az-Latn-AZ");

    private readonly IScheduleService _schedule;
    private readonly ISemesterService _semester;

    public ScheduleDocuments(IScheduleService schedule, ISemesterService semester)
    {
        _schedule = schedule;
        _semester = semester;
    }

    public async Task<ScheduleExport?> GroupCalendarAsync(int groupId, CancellationToken ct = default)
    {
        var result = await _schedule.GetGroupScheduleAsync(groupId, AzClock.Today, ct);
        if (!result.Succeeded)
            return null;

        var schedule = result.Value!;
        var lessons = schedule.Lessons.Select(l => new CalendarLesson(l, Array.Empty<string>()));
        var text = ScheduleCalendarWriter.Build($"AZMİU · {schedule.Group.Code}", $"g{groupId}", lessons,
            await _semester.GetAsync(ct), await _semester.GetHolidaysAsync(ct), DateTime.UtcNow);

        return new ScheduleExport(Encoding.UTF8.GetBytes(text), $"cedvel-{Slug(schedule.Group.Code)}.ics", CalendarType);
    }

    public async Task<ScheduleExport?> TeacherCalendarAsync(Guid teacherId, CancellationToken ct = default)
    {
        var result = await _schedule.GetTeacherScheduleAsync(teacherId, AzClock.Today, ct);
        if (!result.Succeeded)
            return null;

        var schedule = result.Value!;
        var text = ScheduleCalendarWriter.Build($"AZMİU · {schedule.TeacherName}", $"t{teacherId:N}",
            ScheduleCalendarWriter.MergeStreams(schedule.Lessons), await _semester.GetAsync(ct), await _semester.GetHolidaysAsync(ct), DateTime.UtcNow);

        return new ScheduleExport(Encoding.UTF8.GetBytes(text), "cedvel-muellim.ics", CalendarType);
    }

    public async Task<ScheduleExport?> GroupPdfAsync(int groupId, WeekType week, CancellationToken ct = default)
    {
        var result = await _schedule.GetGroupScheduleAsync(groupId, AzClock.Today, ct);
        if (!result.Succeeded)
            return null;

        var schedule = result.Value!;
        var heading = new SchedulePdfHeading(
            $"{schedule.Group.Code} qrupunun dərs cədvəli",
            $"{schedule.Group.FacultyName} · {Labels.Ordinal(schedule.Group.Course)} kurs",
            await SemesterLineAsync(ct));
        var lessons = schedule.Lessons.Select(l => new CalendarLesson(l, Array.Empty<string>())).ToList();

        return new ScheduleExport(SchedulePdfWriter.Build(heading, lessons, week, DateTime.UtcNow),
            $"cedvel-{Slug(schedule.Group.Code)}{WeekSuffix(week)}.pdf", PdfType);
    }

    public async Task<ScheduleExport?> TeacherPdfAsync(Guid teacherId, WeekType week, CancellationToken ct = default)
    {
        var result = await _schedule.GetTeacherScheduleAsync(teacherId, AzClock.Today, ct);
        if (!result.Succeeded)
            return null;

        var schedule = result.Value!;
        var lessons = ScheduleCalendarWriter.MergeStreams(schedule.Lessons);
        var heading = new SchedulePdfHeading(
            $"{schedule.TeacherName} — dərs cədvəli",
            $"{lessons.SelectMany(l => l.Groups).Distinct().Count()} qrup",
            await SemesterLineAsync(ct));

        return new ScheduleExport(SchedulePdfWriter.Build(heading, lessons, week, DateTime.UtcNow),
            $"cedvel-muellim{WeekSuffix(week)}.pdf", PdfType);
    }

    private async Task<string> SemesterLineAsync(CancellationToken ct)
    {
        var semester = await _semester.GetAsync(ct);
        return $"{semester.Title} ({semester.StartDate:dd.MM.yyyy} – {semester.EndDate:dd.MM.yyyy})";
    }

    private static string WeekSuffix(WeekType week) => week switch
    {
        WeekType.Upper => "-ust",
        WeekType.Lower => "-alt",
        _ => string.Empty
    };

    /// <summary>Fayl adında yalnız ASCII: «MM-26-1» → «mm-26-1», «İT» → «it».</summary>
    private static string Slug(string value)
    {
        var folded = value.ToLower(Az).Select(c => c switch
        {
            'ə' => 'e', 'ç' => 'c', 'ş' => 's', 'ğ' => 'g', 'ı' => 'i', 'ö' => 'o', 'ü' => 'u',
            _ => c
        });
        return new string(folded.Select(c => char.IsAsciiLetterOrDigit(c) ? c : '-').ToArray()).Trim('-');
    }
}
