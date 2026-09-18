using Azmiu.Shared.Dtos.Schedule;

namespace Azmiu.Web.Services;

/// <summary>Müəllimin cədvəlində bir sətir: dərs və onun keçirildiyi qrup(lar).</summary>
public sealed record MergedLesson(LessonDto Lesson, IReadOnlyList<string> Groups);

public static class LessonGrouping
{
    /// <summary>
    /// Axın mühazirəsi — eyni gün, para, həftə, fənn və otaqda bir neçə qrup — müəllimin cədvəlində bir sətirdir,
    /// qrupların kodları yan-yana yazılır.
    /// </summary>
    public static List<MergedLesson> MergeStreams(IEnumerable<LessonDto> lessons) =>
        lessons
            .GroupBy(l => (l.DayOfWeek, l.PairNumber, l.StartTime, l.WeekType, l.Subject, l.Room))
            .Select(g => new MergedLesson(
                g.First(),
                g.Select(l => l.GroupCode).OfType<string>().Distinct().OrderBy(c => c, StringComparer.Ordinal).ToList()))
            .OrderBy(m => m.Lesson.DayOfWeek).ThenBy(m => m.Lesson.StartTime).ThenBy(m => m.Lesson.WeekType)
            .ToList();
}
