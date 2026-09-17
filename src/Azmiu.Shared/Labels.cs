using Azmiu.Shared.Dtos.Admin;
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

    /// <summary>Audit jurnalındakı əməliyyat kodunun oxunaqlı adı.</summary>
    public static string AuditAction(string action) => action switch
    {
        AuditActions.FacultyCreated => "Fakültə yaradıldı",
        AuditActions.FacultyDeleted => "Fakültə silindi",
        AuditActions.GroupCreated => "Qrup yaradıldı",
        AuditActions.GroupDeleted => "Qrup silindi",
        AuditActions.SemesterUpdated => "Semestr yeniləndi",
        AuditActions.LessonCreated => "Dərs əlavə edildi",
        AuditActions.LessonUpdated => "Dərs dəyişdirildi",
        AuditActions.LessonDeleted => "Dərs silindi",
        AuditActions.AnnouncementDeleted => "Elan silindi",
        AuditActions.AnnouncementPinned => "Elan sabitləndi",
        AuditActions.AnnouncementUnpinned => "Elanın sabitliyi götürüldü",
        AuditActions.UserRegistered => "Yeni qeydiyyat",
        AuditActions.PasswordReset => "Parol bərpa edildi",
        AuditActions.TwoFactorEnabled => "2FA aktivləşdirildi",
        AuditActions.TwoFactorDisabled => "2FA söndürüldü",
        AuditActions.RecoveryCodesRegenerated => "Ehtiyat kodlar yeniləndi",
        AuditActions.TeacherCreated => "Müəllim hesabı yaradıldı",
        AuditActions.TeacherInvited => "Müəllimə dəvət göndərildi",
        AuditActions.TeacherDeleted => "Müəllim hesabı silindi",
        AuditActions.CourseCreated => "Fənn açıldı",
        AuditActions.CourseDeleted => "Fənn silindi",
        AuditActions.MaterialUploaded => "Material yükləndi",
        AuditActions.MaterialDeleted => "Material silindi",
        AuditActions.AssignmentCreated => "Sərbəst iş tapşırığı yaradıldı",
        AuditActions.AssignmentDeleted => "Sərbəst iş tapşırığı silindi",
        AuditActions.SubmissionReviewed => "Sərbəst iş yoxlanıldı",
        _ => action
    };

    /// <summary>Audit sətrinin rəng tonu — silinmə və təhlükəsizlik hadisələri seçilsin.</summary>
    public static string AuditTone(string action) => action switch
    {
        AuditActions.FacultyDeleted or AuditActions.GroupDeleted or AuditActions.LessonDeleted
            or AuditActions.AnnouncementDeleted or AuditActions.TwoFactorDisabled
            or AuditActions.CourseDeleted or AuditActions.MaterialDeleted or AuditActions.AssignmentDeleted
            or AuditActions.TeacherDeleted => "bad",
        AuditActions.TwoFactorEnabled or AuditActions.RecoveryCodesRegenerated or AuditActions.PasswordReset
            or AuditActions.TeacherCreated or AuditActions.TeacherInvited => "warn",
        AuditActions.FacultyCreated or AuditActions.GroupCreated or AuditActions.LessonCreated
            or AuditActions.CourseCreated or AuditActions.MaterialUploaded or AuditActions.AssignmentCreated => "ok",
        _ => "neu"
    };

    /// <summary>Sərbəst işin vəziyyəti: göndərilib / yoxlanılıb / son tarix keçib.</summary>
    public static string SubmissionState(bool reviewed, bool submitted, bool closed) => (reviewed, submitted, closed) switch
    {
        (true, _, _) => "Yoxlanılıb",
        (false, true, _) => "Yoxlanılır",
        (false, false, true) => "Göndərilməyib",
        _ => "Gözləyir"
    };

    public static string SubmissionTone(bool reviewed, bool submitted, bool closed) => (reviewed, submitted, closed) switch
    {
        (true, _, _) => "ok",
        (false, true, _) => "pri",
        (false, false, true) => "bad",
        _ => "warn"
    };
}
