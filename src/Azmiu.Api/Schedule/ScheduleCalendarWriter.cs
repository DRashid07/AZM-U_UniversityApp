using System.Globalization;
using System.Text;
using Azmiu.Shared;
using Azmiu.Shared.Academic;
using Azmiu.Shared.Dtos.Schedule;
using Azmiu.Shared.Enums;

namespace Azmiu.Api.Schedule;

/// <summary>Təqvimə yazılan bir dərs: müəllimin axın mühazirəsi bir neçə qrupu birlikdə daşıyır.</summary>
public sealed record CalendarLesson(LessonDto Lesson, IReadOnlyList<string> Groups);

/// <summary>
/// Cədvəli iCalendar (RFC 5545) formatına çevirir. Hər dərs semestr boyu təkrarlanan bir hadisədir:
/// «hər həftə» dərsi həftəlik, üst/alt həftə dərsi iki həftədən bir. Bayram günləri həmin hadisədən çıxarılır
/// (EXDATE) və təqvimdə ayrıca bütün günlük hadisə kimi görünür.
/// </summary>
public static class ScheduleCalendarWriter
{
    public const string TimeZoneId = "Asia/Baku";
    private const string Crlf = "\r\n";

    public static string Build(
        string calendarName,
        string uidScope,
        IEnumerable<CalendarLesson> lessons,
        SemesterSettingsDto semester,
        IEnumerable<HolidayDto> holidays,
        DateTime stampUtc)
    {
        var holidayList = holidays.ToList();
        var stamp = stampUtc.ToUniversalTime().ToString("yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture);
        var builder = new StringBuilder();

        void Line(string text) => builder.Append(Fold(text)).Append(Crlf);

        Line("BEGIN:VCALENDAR");
        Line("VERSION:2.0");
        Line("PRODID:-//AZMIU//Telebe portali//AZ");
        Line("CALSCALE:GREGORIAN");
        Line("METHOD:PUBLISH");
        Line("X-WR-CALNAME:" + Escape(calendarName));
        Line("X-WR-CALDESC:" + Escape($"{semester.Title} · AZMİU tələbə portalı"));
        Line("X-WR-TIMEZONE:" + TimeZoneId);
        // Abunə olan təqvim cədvəl dəyişikliklərini bu aralıqla yenidən yükləyir.
        Line("REFRESH-INTERVAL;VALUE=DURATION:PT12H");
        Line("X-PUBLISHED-TTL:PT12H");

        // Bakıda 2016-dan yay vaxtı yoxdur — sabit +04:00.
        Line("BEGIN:VTIMEZONE");
        Line("TZID:" + TimeZoneId);
        Line("BEGIN:STANDARD");
        Line("DTSTART:19700101T000000");
        Line("TZOFFSETFROM:+0400");
        Line("TZOFFSETTO:+0400");
        Line("TZNAME:+04");
        Line("END:STANDARD");
        Line("END:VTIMEZONE");

        var until = LocalDateTime(semester.EndDate, new TimeOnly(23, 59, 59)).ToUniversalTime()
            .ToString("yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture);

        foreach (var item in lessons)
        {
            var lesson = item.Lesson;
            var interval = lesson.WeekType == WeekType.Both ? 1 : 2;
            if (FirstOccurrence(lesson, semester) is not { } first)
                continue;

            var excluded = new List<DateOnly>();
            for (var date = first; date <= semester.EndDate; date = date.AddDays(7 * interval))
            {
                if (SemesterCalendar.HolidayOn(holidayList, date) is not null)
                    excluded.Add(date);
            }

            var groups = item.Groups.Count > 0 ? item.Groups : lesson.GroupCode is { } code ? new[] { code } : Array.Empty<string>();

            Line("BEGIN:VEVENT");
            Line($"UID:azmiu-{uidScope}-{lesson.Id}-{semester.StartDate:yyyyMMdd}@portal.azmiu.edu.az");
            Line("DTSTAMP:" + stamp);
            Line($"DTSTART;TZID={TimeZoneId}:{Local(first, lesson.StartTime)}");
            Line($"DTEND;TZID={TimeZoneId}:{Local(first, lesson.EndTime)}");
            Line($"RRULE:FREQ=WEEKLY;INTERVAL={interval};UNTIL={until}");
            if (excluded.Count > 0)
                Line($"EXDATE;TZID={TimeZoneId}:" + string.Join(",", excluded.Select(d => Local(d, lesson.StartTime))));
            Line("SUMMARY:" + Escape(Summary(lesson, groups)));
            if (!string.IsNullOrWhiteSpace(lesson.Room))
                Line("LOCATION:" + Escape(lesson.Room));
            Line("DESCRIPTION:" + Escape(Description(lesson, groups)));
            Line("CATEGORIES:" + Escape(Labels.Lesson(lesson.LessonType)));
            Line("TRANSP:OPAQUE");
            Line("END:VEVENT");
        }

        // Bayramlar və imtahan sessiyası — dərs olmayan günlər təqvimdə də görünsün.
        var lastDay = semester.ExamEndDate ?? semester.EndDate;
        foreach (var holiday in holidayList.Where(h => h.EndDate >= semester.StartDate && h.StartDate <= lastDay))
            AllDay(Line, $"azmiu-holiday-{holiday.Id}", stamp, holiday.StartDate, holiday.EndDate, $"Bayram: {holiday.Name}", "Dərs keçirilmir.");

        if (semester.ExamStartDate is { } examStart && semester.ExamEndDate is { } examEnd)
            AllDay(Line, $"azmiu-exams-{examStart:yyyyMMdd}", stamp, examStart, examEnd, "İmtahan sessiyası",
                "İmtahanların vaxtını fakültənin elanlarından izləyin.");

        Line("END:VCALENDAR");
        return builder.ToString();
    }

    /// <summary>
    /// Müəllimin axın mühazirəsi (eyni vaxt, fənn, otaq və növ, fərqli qruplar) bir hadisəyə birləşir —
    /// təqvimdə eyni saata iki dəfə yazılmasın.
    /// </summary>
    public static List<CalendarLesson> MergeStreams(IEnumerable<LessonDto> lessons) =>
        lessons
            .GroupBy(l => (l.DayOfWeek, l.StartTime, l.EndTime, l.WeekType, l.LessonType,
                Subject: LessonConflicts.Normalize(l.Subject), Room: LessonConflicts.Normalize(l.Room)))
            .Select(g => new CalendarLesson(
                g.OrderBy(l => l.Id).First(),
                g.Select(l => l.GroupCode).OfType<string>().Distinct().OrderBy(c => c, StringComparer.Ordinal).ToList()))
            .OrderBy(l => l.Lesson.DayOfWeek).ThenBy(l => l.Lesson.StartTime)
            .ToList();

    /// <summary>Semestr başlayandan sonra dərsin ilk keçirildiyi gün (həftənin növünə uyğun); semestrə düşmürsə null.</summary>
    public static DateOnly? FirstOccurrence(LessonDto lesson, SemesterSettingsDto semester)
    {
        var monday = SemesterCalendar.MondayOf(semester.StartDate);
        for (var week = 0; week < 3; week++)
        {
            var date = monday.AddDays(7 * week + lesson.DayOfWeek - 1);
            if (date < semester.StartDate)
                continue;
            if (date > semester.EndDate)
                return null;
            if (lesson.WeekType == WeekType.Both ||
                SemesterCalendar.WeekTypeOn(semester.StartDate, semester.FirstWeek, date) == lesson.WeekType)
                return date;
        }
        return null;
    }

    private static string Summary(LessonDto lesson, IReadOnlyList<string> groups)
    {
        var text = $"{lesson.Subject} ({Labels.Lesson(lesson.LessonType).ToLower(CultureInfo.GetCultureInfo("az-Latn-AZ"))})";
        return groups.Count > 1 ? $"{text} · {string.Join(", ", groups)}" : text;
    }

    private static string Description(LessonDto lesson, IReadOnlyList<string> groups)
    {
        var lines = new List<string>();
        if (!string.IsNullOrWhiteSpace(lesson.Teacher))
            lines.Add("Müəllim: " + lesson.Teacher);
        if (groups.Count > 0)
            lines.Add((groups.Count > 1 ? "Qruplar: " : "Qrup: ") + string.Join(", ", groups));
        lines.Add($"{Labels.Ordinal(lesson.PairNumber)} para · {Labels.Week(lesson.WeekType)}");
        return string.Join("\n", lines);
    }

    private static void AllDay(Action<string> line, string uid, string stamp, DateOnly start, DateOnly end, string summary, string description)
    {
        line("BEGIN:VEVENT");
        line($"UID:{uid}@portal.azmiu.edu.az");
        line("DTSTAMP:" + stamp);
        line($"DTSTART;VALUE=DATE:{start:yyyyMMdd}");
        // Bütün günlük hadisənin sonu daxil deyil — son günün ertəsi yazılır.
        line($"DTEND;VALUE=DATE:{end.AddDays(1):yyyyMMdd}");
        line("SUMMARY:" + Escape(summary));
        line("DESCRIPTION:" + Escape(description));
        line("TRANSP:TRANSPARENT");
        line("END:VEVENT");
    }

    private static string Local(DateOnly date, TimeOnly time) =>
        date.ToDateTime(time).ToString("yyyyMMdd'T'HHmmss", CultureInfo.InvariantCulture);

    private static DateTime LocalDateTime(DateOnly date, TimeOnly time) =>
        AzClock.FromAz(date.ToDateTime(time));

    /// <summary>RFC 5545 mətni: «\», «;», «,» və sətir sonu qaçırılır.</summary>
    public static string Escape(string value) =>
        value.Replace("\\", "\\\\").Replace(";", "\\;").Replace(",", "\\,").Replace("\r\n", "\\n").Replace("\n", "\\n");

    /// <summary>75 baytdan uzun sətir bölünür (davamı boşluqla başlayır); UTF-8 simvolu yarıdan kəsilmir.</summary>
    public static string Fold(string line)
    {
        if (Encoding.UTF8.GetByteCount(line) <= 75)
            return line;

        var builder = new StringBuilder();
        var bytes = 0;
        var limit = 75;
        foreach (var rune in line.EnumerateRunes())
        {
            var size = rune.Utf8SequenceLength;
            if (bytes + size > limit)
            {
                builder.Append(Crlf).Append(' ');
                bytes = 0;
                limit = 74;
            }
            builder.Append(rune.ToString());
            bytes += size;
        }
        return builder.ToString();
    }
}
