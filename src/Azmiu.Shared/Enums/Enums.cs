namespace Azmiu.Shared.Enums;

/// <summary>Dərsin hansı həftədə keçirildiyi.</summary>
public enum WeekType
{
    Both = 0,
    Upper = 1,
    Lower = 2
}

public enum LessonType
{
    Lecture = 0,
    Seminar = 1,
    Laboratory = 2
}

public enum AnnouncementSource
{
    University = 0,
    Student = 1,

    /// <summary>Müəllimin elanı — «Universitet elanları» lentində «Müəllim elanı» kimi göstərilir.</summary>
    Teacher = 2
}

public static class AnnouncementSourceExtensions
{
    /// <summary>Universitet əməkdaşının (admin və ya müəllim) elanı — tələbə elanları ilə qarışmır.</summary>
    public static bool IsStaff(this AnnouncementSource source) =>
        source is AnnouncementSource.University or AnnouncementSource.Teacher;
}

/// <summary>Günün tədris ilindəki yeri: dərslər hələ başlamayıb, gedir, imtahan sessiyasıdır və ya tətildir.</summary>
public enum SemesterPhase
{
    BeforeStart = 0,
    Teaching = 1,
    Exams = 2,
    Break = 3
}

public enum AnnouncementCategory
{
    General = 0,
    Academic = 1,
    Exam = 2,
    Event = 3,
    Scholarship = 4,
    LostFound = 10,
    Housing = 11,
    StudyMaterials = 12,
    Club = 13,
    Other = 14
}

/// <summary>
/// Hesabın təsdiqi: universitet domenindən (@azmiu.edu.az) qeydiyyat dərhal təsdiqlənir, başqa e-poçtla
/// qeydiyyat isə admin təsdiq edənə qədər buluda və elan yazmağa çıxış vermir.
/// </summary>
public enum AccountApproval
{
    Approved = 0,
    Pending = 1
}

/// <summary>Tələbənin qrup dəyişmə sorğusu.</summary>
public enum RequestStatus
{
    Pending = 0,
    Approved = 1,
    Rejected = 2
}

public enum ReportReason
{
    Spam = 0,
    Advertising = 1,
    Offensive = 2,
    PersonalData = 3,
    Other = 4
}

public enum ReportStatus
{
    Open = 0,
    Resolved = 1,
    Dismissed = 2
}

/// <summary>Əlaqə formasındakı müraciətin mövzusu — admin siyahını buna görə süzür.</summary>
public enum ContactTopic
{
    Portal = 0,
    Schedule = 1,
    Account = 2,
    Suggestion = 3,
    Other = 4
}

public enum ContactStatus
{
    New = 0,
    Handled = 1
}

/// <summary>Ana səhifədəki xidmət kartının rəngi — hamısı AZMİU palitrasındandır.</summary>
public enum SiteTone
{
    Navy = 0,
    Orange = 1,
    Green = 2,
    Sky = 3
}

/// <summary>Xidmət kartının sağındakı dekorativ «ekran» (masaüstündə görünür).</summary>
public enum ServiceVisual
{
    None = 0,
    Week = 1,
    Calendar = 2,
    Announcements = 3,
    Cloud = 4,
    Notifications = 5
}

/// <summary>Cədvəl idxalı: mövcud dərslərə əlavə et və ya fayldakı qrupların cədvəlini tamamilə əvəz et.</summary>
public enum ImportMode
{
    Merge = 0,
    ReplaceGroups = 1
}
