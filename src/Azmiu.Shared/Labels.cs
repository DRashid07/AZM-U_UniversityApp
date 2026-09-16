using Azmiu.Shared.Enums;

namespace Azmiu.Shared;

/// <summary>Enum-ların istifadəçiyə görünən adları və ikonları — Api və Web eyni mətnləri işlədir.</summary>
public static class Labels
{
    public static string Week(WeekType week) => week switch
    {
        WeekType.Upper => "Üst həftə",
        WeekType.Lower => "Alt həftə",
        _ => "Hər həftə"
    };

    public static string Lesson(LessonType type) => type switch
    {
        LessonType.Seminar => "Məşğələ",
        LessonType.Laboratory => "Laboratoriya",
        _ => "Mühazirə"
    };

    public static string LessonShort(LessonType type) => type switch
    {
        LessonType.Seminar => "məş",
        LessonType.Laboratory => "lab",
        _ => "müh"
    };

    public static readonly AnnouncementCategory[] UniversityCategories =
    {
        AnnouncementCategory.General,
        AnnouncementCategory.Academic,
        AnnouncementCategory.Exam,
        AnnouncementCategory.Event,
        AnnouncementCategory.Scholarship
    };

    public static readonly AnnouncementCategory[] StudentCategories =
    {
        AnnouncementCategory.LostFound,
        AnnouncementCategory.Housing,
        AnnouncementCategory.StudyMaterials,
        AnnouncementCategory.Club,
        AnnouncementCategory.Event,
        AnnouncementCategory.Other
    };

    public static string Category(AnnouncementCategory category) => category switch
    {
        AnnouncementCategory.Academic => "Tədris",
        AnnouncementCategory.Exam => "İmtahan",
        AnnouncementCategory.Event => "Tədbir",
        AnnouncementCategory.Scholarship => "Təqaüd",
        AnnouncementCategory.LostFound => "İtirilmiş / tapılmış",
        AnnouncementCategory.Housing => "Yaşayış / kirayə",
        AnnouncementCategory.StudyMaterials => "Kitab və material",
        AnnouncementCategory.Club => "Dərnək / klub",
        AnnouncementCategory.Other => "Digər",
        _ => "Ümumi"
    };

    public static string CategoryIcon(AnnouncementCategory category) => category switch
    {
        AnnouncementCategory.Academic => "fa-solid fa-book-open",
        AnnouncementCategory.Exam => "fa-solid fa-file-pen",
        AnnouncementCategory.Event => "fa-solid fa-calendar-day",
        AnnouncementCategory.Scholarship => "fa-solid fa-award",
        AnnouncementCategory.LostFound => "fa-solid fa-magnifying-glass-location",
        AnnouncementCategory.Housing => "fa-solid fa-house-chimney",
        AnnouncementCategory.StudyMaterials => "fa-solid fa-book",
        AnnouncementCategory.Club => "fa-solid fa-people-group",
        AnnouncementCategory.Other => "fa-solid fa-shapes",
        _ => "fa-solid fa-bullhorn"
    };

    /// <summary>CSS rəng sinfi: pri / warn / bad / ok / acc / neu.</summary>
    public static string CategoryTone(AnnouncementCategory category) => category switch
    {
        AnnouncementCategory.Exam => "bad",
        AnnouncementCategory.Academic => "pri",
        AnnouncementCategory.Event => "acc",
        AnnouncementCategory.Scholarship => "ok",
        AnnouncementCategory.LostFound => "warn",
        AnnouncementCategory.Housing => "ok",
        AnnouncementCategory.StudyMaterials => "pri",
        AnnouncementCategory.Club => "acc",
        _ => "neu"
    };
}
