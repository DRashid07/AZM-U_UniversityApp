using Azmiu.Shared.Enums;

namespace Azmiu.Shared.Academic;

/// <summary>
/// Üst/alt həftə hesabı. Semestrin başladığı həftə <c>firstWeek</c> sayılır,
/// sonrakı hər həftə növbə ilə dəyişir. Həftə bazar ertəsindən başlayır.
/// </summary>
public static class SemesterCalendar
{
    public static DateOnly MondayOf(DateOnly date) =>
        date.AddDays(-(((int)date.DayOfWeek + 6) % 7));

    public static int WeekIndex(DateOnly semesterStart, DateOnly date) =>
        (int)Math.Floor((MondayOf(date).DayNumber - MondayOf(semesterStart).DayNumber) / 7.0);

    public static WeekType WeekTypeOn(DateOnly semesterStart, WeekType firstWeek, DateOnly date)
    {
        var first = firstWeek == WeekType.Lower ? WeekType.Lower : WeekType.Upper;
        var even = ((WeekIndex(semesterStart, date) % 2) + 2) % 2 == 0;
        return even ? first : Opposite(first);
    }

    public static WeekType Opposite(WeekType week) =>
        week == WeekType.Upper ? WeekType.Lower : WeekType.Upper;

    /// <summary>Dərs seçilmiş həftədə keçirilirmi? <see cref="WeekType.Both"/> seçimi hamısını göstərir.</summary>
    public static bool OccursIn(WeekType lessonWeek, WeekType selected) =>
        selected == WeekType.Both || lessonWeek == WeekType.Both || lessonWeek == selected;

    public static readonly (TimeOnly Start, TimeOnly End)[] Bells =
    {
        (new TimeOnly(8, 30), new TimeOnly(9, 50)),
        (new TimeOnly(10, 5), new TimeOnly(11, 25)),
        (new TimeOnly(11, 40), new TimeOnly(13, 0)),
        (new TimeOnly(13, 30), new TimeOnly(14, 50)),
        (new TimeOnly(15, 5), new TimeOnly(16, 25)),
        (new TimeOnly(16, 40), new TimeOnly(18, 0))
    };

    public static (TimeOnly Start, TimeOnly End) BellFor(int pair) =>
        Bells[Math.Clamp(pair, 1, Bells.Length) - 1];

    public static readonly string[] DayNames =
        { "Bazar ertəsi", "Çərşənbə axşamı", "Çərşənbə", "Cümə axşamı", "Cümə", "Şənbə", "Bazar" };

    /// <summary>1 = bazar ertəsi … 7 = bazar.</summary>
    public static string DayName(int day) => DayNames[Math.Clamp(day, 1, 7) - 1];

    public static int IsoDay(DateOnly date) => ((int)date.DayOfWeek + 6) % 7 + 1;
}
