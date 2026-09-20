using Azmiu.Shared.Dtos.Admin;
using Azmiu.Shared.Enums;

namespace Azmiu.Shared;

/// <summary>Enum-ların istifadəçiyə görünən adları və ikonları — Api və Web eyni mətnləri işlədir.</summary>
public static class Labels
{
    /// <summary>1-ci, 2-ci, 3-cü, 4-cü, 5-ci, 6-cı … — Azərbaycan dilində sıra şəkilçisi.</summary>
    public static string Ordinal(int number)
    {
        // Şəkilçi sonuncu sıfırdan fərqli sözün saitinə uyğunlaşır: bir-ci, üç-cü, altı-cı, on-cu, qırx-cı, yüz-cü.
        string[] units = { "", "ci", "ci", "cü", "cü", "ci", "cı", "ci", "ci", "cu" };
        string[] tens = { "", "cu", "ci", "cu", "cı", "ci", "cı", "ci", "ci", "cı" };

        var n = Math.Abs(number);
        var suffix = n % 10 != 0 ? units[n % 10]
            : n % 100 != 0 ? tens[n % 100 / 10]
            : "cü";
        return $"{number}-{suffix}";
    }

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

    public static string Source(AnnouncementSource source) => source switch
    {
        AnnouncementSource.University => "Rəsmi universitet elanı",
        AnnouncementSource.Teacher => "Müəllim elanı",
        _ => "Tələbə elanı"
    };

    public static string SourceShort(AnnouncementSource source) => source switch
    {
        AnnouncementSource.University => "Rəsmi",
        AnnouncementSource.Teacher => "Müəllim",
        _ => "Tələbə"
    };

    public static string SourceIcon(AnnouncementSource source) => source switch
    {
        AnnouncementSource.University => "fa-solid fa-building-columns",
        AnnouncementSource.Teacher => "fa-solid fa-chalkboard-user",
        _ => "fa-solid fa-user-group"
    };

    /// <summary>Semestrdən kənar dövrün adı (həftə kartında «Üst həftə» yerinə yazılır).</summary>
    public static string Phase(SemesterPhase phase) => phase switch
    {
        SemesterPhase.BeforeStart => "Dərslər başlamayıb",
        SemesterPhase.Exams => "İmtahan sessiyası",
        SemesterPhase.Break => "Tətil",
        _ => "Tədris dövrü"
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

    /// <summary>«Hamısı» bölməsi üçün: hər iki lentin kateqoriyaları, təkrar olmadan (Tədbir hər ikisindədir).</summary>
    public static readonly AnnouncementCategory[] AllCategories =
        UniversityCategories.Concat(StudentCategories).Distinct().ToArray();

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
        AuditActions.HolidayCreated => "Bayram günü əlavə edildi",
        AuditActions.HolidayDeleted => "Bayram günü silindi",
        AuditActions.StudentGroupChosen => "Tələbə qrup seçdi",
        AuditActions.FacultyUpdated => "Fakültə dəyişdirildi",
        AuditActions.GroupUpdated => "Qrup dəyişdirildi",
        AuditActions.CoursesAdvanced => "Qrupların kursu artırıldı",
        AuditActions.ScheduleImported => "Cədvəl fayldan yükləndi",
        AuditActions.ScheduleCopied => "Cədvəl köçürüldü",
        AuditActions.AnnouncementUpdated => "Elan redaktə edildi",
        AuditActions.ReportResolved => "Şikayət qəbul edildi",
        AuditActions.ReportDismissed => "Şikayət rədd edildi",
        AuditActions.PasswordChanged => "Şifrə dəyişdirildi",
        AuditActions.EmailChanged => "E-poçt dəyişdirildi",
        AuditActions.AccountDeleted => "Hesab silindi",
        AuditActions.UserApproved => "Hesab təsdiqləndi",
        AuditActions.UserRejected => "Qeydiyyat rədd edildi",
        AuditActions.UserBlocked => "Hesab bloklandı",
        AuditActions.UserUnblocked => "Blok götürüldü",
        AuditActions.UserGroupChanged => "Tələbənin qrupu dəyişdirildi",
        AuditActions.AdminGranted => "Admin hüququ verildi",
        AuditActions.AdminRevoked => "Admin hüququ götürüldü",
        AuditActions.GroupRequestApproved => "Qrup dəyişmə sorğusu təsdiqləndi",
        AuditActions.GroupRequestRejected => "Qrup dəyişmə sorğusu rədd edildi",
        AuditActions.CourseUpdated => "Fənn dəyişdirildi",
        AuditActions.AssignmentUpdated => "Tapşırıq dəyişdirildi",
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
        AuditActions.SiteContentUpdated => "Sayt məzmunu dəyişdirildi",
        AuditActions.SiteContentDeleted => "Sayt məzmunundan silindi",
        _ => action
    };

    /// <summary>Audit sətrinin rəng tonu — silinmə və təhlükəsizlik hadisələri seçilsin.</summary>
    public static string AuditTone(string action) => action switch
    {
        AuditActions.FacultyDeleted or AuditActions.GroupDeleted or AuditActions.LessonDeleted
            or AuditActions.AnnouncementDeleted or AuditActions.TwoFactorDisabled
            or AuditActions.CourseDeleted or AuditActions.MaterialDeleted or AuditActions.AssignmentDeleted
            or AuditActions.TeacherDeleted or AuditActions.HolidayDeleted
            or AuditActions.AccountDeleted or AuditActions.UserRejected or AuditActions.UserBlocked
            or AuditActions.AdminRevoked or AuditActions.ReportResolved or AuditActions.SiteContentDeleted => "bad",
        AuditActions.TwoFactorEnabled or AuditActions.RecoveryCodesRegenerated or AuditActions.PasswordReset
            or AuditActions.TeacherCreated or AuditActions.TeacherInvited
            or AuditActions.PasswordChanged or AuditActions.EmailChanged or AuditActions.AdminGranted
            or AuditActions.ScheduleImported or AuditActions.CoursesAdvanced => "warn",
        AuditActions.FacultyCreated or AuditActions.GroupCreated or AuditActions.LessonCreated
            or AuditActions.CourseCreated or AuditActions.MaterialUploaded or AuditActions.AssignmentCreated
            or AuditActions.HolidayCreated or AuditActions.UserApproved or AuditActions.UserUnblocked
            or AuditActions.GroupRequestApproved => "ok",
        _ => "neu"
    };

    /// <summary>Ana səhifədəki xidmət kartının rəngi (admin paneldəki seçim).</summary>
    public static string Tone(SiteTone tone) => tone switch
    {
        SiteTone.Orange => "Narıncı",
        SiteTone.Green => "Yaşıl",
        SiteTone.Sky => "Açıq göy",
        _ => "Tünd göy"
    };

    /// <summary>Xidmət kartının sağındakı «ekran».</summary>
    public static string Visual(ServiceVisual visual) => visual switch
    {
        ServiceVisual.Week => "Həftə kartı və dərslər",
        ServiceVisual.Calendar => "Təqvimdə bir gün",
        ServiceVisual.Announcements => "Elan kartları",
        ServiceVisual.Cloud => "Bulud faylları və bal",
        ServiceVisual.Notifications => "Bildirişlər",
        _ => "Yoxdur (yalnız mətn)"
    };

    public static readonly ReportReason[] ReportReasons =
        { ReportReason.Spam, ReportReason.Advertising, ReportReason.Offensive, ReportReason.PersonalData, ReportReason.Other };

    public static string Report(ReportReason reason) => reason switch
    {
        ReportReason.Spam => "Spam və ya təkrar elan",
        ReportReason.Advertising => "Reklam",
        ReportReason.Offensive => "Təhqir və ya kobud dil",
        ReportReason.PersonalData => "Başqasının şəxsi məlumatı",
        _ => "Digər"
    };

    public static string ReportStatusLabel(ReportStatus status) => status switch
    {
        ReportStatus.Resolved => "Qəbul edildi",
        ReportStatus.Dismissed => "Rədd edildi",
        _ => "Baxılmayıb"
    };

    public static string RequestStatusLabel(RequestStatus status) => status switch
    {
        RequestStatus.Approved => "Təsdiqləndi",
        RequestStatus.Rejected => "Rədd edildi",
        _ => "Gözləyir"
    };

    public static readonly ContactTopic[] ContactTopics =
        { ContactTopic.Portal, ContactTopic.Schedule, ContactTopic.Account, ContactTopic.Suggestion, ContactTopic.Other };

    public static string Contact(ContactTopic topic) => topic switch
    {
        ContactTopic.Portal => "Portal işləmir / xəta",
        ContactTopic.Schedule => "Cədvəldə səhv",
        ContactTopic.Account => "Hesab və təsdiq",
        ContactTopic.Suggestion => "Təklif",
        _ => "Digər"
    };

    public static string ContactIcon(ContactTopic topic) => topic switch
    {
        ContactTopic.Portal => "fa-solid fa-bug",
        ContactTopic.Schedule => "fa-regular fa-calendar-xmark",
        ContactTopic.Account => "fa-solid fa-user-shield",
        ContactTopic.Suggestion => "fa-regular fa-lightbulb",
        _ => "fa-regular fa-comment"
    };

    public static string Approval(AccountApproval approval) => approval switch
    {
        AccountApproval.Pending => "Təsdiq gözləyir",
        _ => "Təsdiqlənib"
    };

    /// <summary>Bildiriş növünün ikonu (Font Awesome).</summary>
    public static string NotificationIcon(string type) => type switch
    {
        Dtos.Notifications.NotificationTypes.Assignment => "fa-solid fa-list-check",
        Dtos.Notifications.NotificationTypes.Material => "fa-regular fa-file-pdf",
        Dtos.Notifications.NotificationTypes.Deadline => "fa-regular fa-hourglass-half",
        Dtos.Notifications.NotificationTypes.Grade => "fa-solid fa-star",
        Dtos.Notifications.NotificationTypes.Submission => "fa-solid fa-inbox",
        Dtos.Notifications.NotificationTypes.Announcement => "fa-solid fa-bullhorn",
        Dtos.Notifications.NotificationTypes.Account => "fa-solid fa-user-shield",
        Dtos.Notifications.NotificationTypes.GroupRequest => "fa-solid fa-users-rectangle",
        Dtos.Notifications.NotificationTypes.Report => "fa-solid fa-flag",
        Dtos.Notifications.NotificationTypes.Contact => "fa-regular fa-envelope",
        _ => "fa-regular fa-bell"
    };

    public static string NotificationTone(string type) => type switch
    {
        Dtos.Notifications.NotificationTypes.Deadline or Dtos.Notifications.NotificationTypes.Report => "warn",
        Dtos.Notifications.NotificationTypes.Grade or Dtos.Notifications.NotificationTypes.Account => "ok",
        Dtos.Notifications.NotificationTypes.Announcement => "acc",
        _ => "pri"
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
