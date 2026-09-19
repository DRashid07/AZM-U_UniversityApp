using System.Globalization;
using System.Text;
using Azmiu.Shared;
using Azmiu.Shared.Academic;
using Azmiu.Shared.Enums;

namespace Azmiu.Api.Schedule;

/// <summary>
/// Otaq və müəllim toqquşması: eyni vaxtda (gün, üst-üstə düşən saat və həftə) başqa qrupun dərsi eyni otaqda
/// və ya eyni müəllimlədir. İstisna axındır — eyni fənn eyni müəllimlə eyni otaqda bir neçə qrupa birlikdə
/// keçirilir; belə dərslər toqquşma sayılmır.
/// </summary>
/// <remarks>
/// Adlar SQL-də yox, burada müqayisə olunur: SQLite-ın <c>lower()</c> funksiyası yalnız ASCII hərfləri kiçildir,
/// «İ», «Ə» isə olduğu kimi qalır.
/// </remarks>
public static class LessonConflicts
{
    private static readonly CultureInfo Az = CultureInfo.GetCultureInfo("az-Latn-AZ");

    public sealed record Slot(
        int? LessonId,
        int GroupId,
        string GroupCode,
        int Day,
        TimeOnly Start,
        TimeOnly End,
        WeekType Week,
        string Subject,
        string? Teacher,
        Guid? TeacherId,
        string? Room);

    public enum Kind { Room, Teacher }

    public sealed record Conflict(Kind Kind, Slot Candidate, Slot Other, string Message);

    /// <summary>
    /// <paramref name="candidate"/> başqa qrupların dərsləri ilə toqquşursa, birinci toqquşma; yoxdursa null.
    /// Eyni qrupun öz dərsləri burada yoxlanılmır — onu para yoxlaması tutur.
    /// </summary>
    public static Conflict? Find(Slot candidate, IEnumerable<Slot> others)
    {
        foreach (var other in others)
        {
            if (Check(candidate, other) is { } conflict)
                return conflict;
        }
        return null;
    }

    public static Conflict? Check(Slot candidate, Slot other)
    {
        if (other.GroupId == candidate.GroupId || (candidate.LessonId is { } id && other.LessonId == id))
            return null;
        if (!SameTime(candidate, other) || IsStream(candidate, other))
            return null;

        if (SameTeacher(candidate, other))
        {
            var teacher = candidate.Teacher ?? other.Teacher ?? "Müəllim";
            return new Conflict(Kind.Teacher, candidate, other,
                $"«{teacher}» bu vaxt başqa dərsdədir: {Describe(other)}. " +
                "Axın mühazirəsidirsə, fənn, müəllim və otaq hər iki qrupda eyni yazılmalıdır.");
        }

        if (SameRoom(candidate, other))
        {
            return new Conflict(Kind.Room, candidate, other,
                $"«{candidate.Room}» otağı bu vaxt məşğuldur: {Describe(other)}. " +
                "Axın mühazirəsidirsə, fənn, müəllim və otaq hər iki qrupda eyni yazılmalıdır.");
        }

        return null;
    }

    /// <summary>Cədvəldəki bütün toqquşmalar (hər cüt bir dəfə) — admin köhnə məlumatı yoxlasın deyə.</summary>
    public static List<Conflict> FindAll(IReadOnlyCollection<Slot> slots)
    {
        var result = new List<Conflict>();
        foreach (var day in slots.GroupBy(s => s.Day))
        {
            var list = day.OrderBy(s => s.Start).ToList();
            for (var i = 0; i < list.Count; i++)
            {
                for (var j = i + 1; j < list.Count && list[j].Start < list[i].End; j++)
                {
                    if (Check(list[i], list[j]) is { } conflict)
                        result.Add(conflict);
                }
            }
        }
        return result;
    }

    public static bool SameTime(Slot a, Slot b) =>
        a.Day == b.Day && a.Start < b.End && b.Start < a.End && WeeksOverlap(a.Week, b.Week);

    public static bool WeeksOverlap(WeekType a, WeekType b) => a == WeekType.Both || b == WeekType.Both || a == b;

    /// <summary>
    /// Hər iki dərsdə müəllim hesabı seçilibsə, hesablar müqayisə olunur (adaşlar fərqli adamdır);
    /// yoxsa cədvəldə yazılan adlar.
    /// </summary>
    public static bool SameTeacher(Slot a, Slot b)
    {
        if (a.TeacherId is { } left && b.TeacherId is { } right)
            return left == right;

        var nameA = Normalize(a.Teacher);
        return nameA.Length > 0 && nameA == Normalize(b.Teacher);
    }

    public static bool SameRoom(Slot a, Slot b)
    {
        var room = Normalize(a.Room);
        return room.Length > 0 && room == Normalize(b.Room);
    }

    /// <summary>
    /// Axın: fənn eynidir, müəllim eynidir (və ya heç birində yazılmayıb), otaq eynidir (və ya birində yazılmayıb).
    /// </summary>
    public static bool IsStream(Slot a, Slot b)
    {
        if (Normalize(a.Subject) != Normalize(b.Subject))
            return false;

        var noTeacher = a.TeacherId is null && b.TeacherId is null && Normalize(a.Teacher).Length == 0 && Normalize(b.Teacher).Length == 0;
        if (!noTeacher && !SameTeacher(a, b))
            return false;

        return Normalize(a.Room).Length == 0 || Normalize(b.Room).Length == 0 || SameRoom(a, b);
    }

    /// <summary>
    /// «III korpus, 214» və «iii korpus 214» eyni otaqdır: yalnız hərf və rəqəmlər, kiçik hərflə. Azərbaycan
    /// dilində «I» kiçik «ı» olur — rum rəqəmi «III» ilə «iii» fərqlənməsin deyə «ı» da «i» sayılır.
    /// </summary>
    public static string Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return string.Empty;

        var builder = new StringBuilder(value.Length);
        var space = false;
        foreach (var lower in value.Trim().ToLower(Az))
        {
            var ch = lower == 'ı' ? 'i' : lower;
            if (char.IsLetterOrDigit(ch))
            {
                if (space && builder.Length > 0)
                    builder.Append(' ');
                builder.Append(ch);
                space = false;
            }
            else
            {
                space = true;
            }
        }
        return builder.ToString();
    }

    /// <summary>«MM-26-1 · Memarlıq tarixi · Çərşənbə axşamı 10:05–11:25, üst həftə · III korpus, 214».</summary>
    public static string Describe(Slot slot)
    {
        var parts = new List<string>
        {
            slot.GroupCode,
            slot.Subject,
            $"{SemesterCalendar.DayName(slot.Day)} {slot.Start:HH\\:mm}–{slot.End:HH\\:mm}, {Labels.Week(slot.Week).ToLower(Az)}"
        };
        if (!string.IsNullOrWhiteSpace(slot.Room))
            parts.Add(slot.Room);
        return string.Join(" · ", parts);
    }
}
