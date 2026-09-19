namespace Azmiu.Shared.Dtos.Admin;

public class AuditLogDto
{
    public int Id { get; set; }
    public Guid? ActorId { get; set; }
    public string ActorName { get; set; } = string.Empty;
    public string? ActorRole { get; set; }
    public string? IpAddress { get; set; }
    public string Action { get; set; } = string.Empty;
    public string? EntityType { get; set; }
    public string? EntityId { get; set; }
    public string? Details { get; set; }
    public DateTime CreatedAt { get; set; }
}

/// <summary>
/// Audit əməliyyatlarının maşın oxunaqlı kodları. Kod dəyişməz qalır (köhnə qeydlər oxunaqlı olsun),
/// istifadəçiyə görünən mətn <see cref="Labels.AuditAction"/> ilə verilir.
/// </summary>
public static class AuditActions
{
    public const string FacultyCreated = "FacultyCreated";
    public const string FacultyDeleted = "FacultyDeleted";
    public const string GroupCreated = "GroupCreated";
    public const string GroupDeleted = "GroupDeleted";
    public const string SemesterUpdated = "SemesterUpdated";
    public const string LessonCreated = "LessonCreated";
    public const string LessonUpdated = "LessonUpdated";
    public const string LessonDeleted = "LessonDeleted";
    public const string AnnouncementDeleted = "AnnouncementDeleted";
    public const string AnnouncementPinned = "AnnouncementPinned";
    public const string AnnouncementUnpinned = "AnnouncementUnpinned";
    public const string UserRegistered = "UserRegistered";
    public const string PasswordReset = "PasswordReset";
    public const string TeacherCreated = "TeacherCreated";
    public const string TeacherInvited = "TeacherInvited";
    public const string TeacherDeleted = "TeacherDeleted";
    public const string CourseCreated = "CourseCreated";
    public const string CourseDeleted = "CourseDeleted";
    public const string MaterialUploaded = "MaterialUploaded";
    public const string MaterialDeleted = "MaterialDeleted";
    public const string AssignmentCreated = "AssignmentCreated";
    public const string AssignmentDeleted = "AssignmentDeleted";
    public const string SubmissionReviewed = "SubmissionReviewed";
    public const string HolidayCreated = "HolidayCreated";
    public const string HolidayDeleted = "HolidayDeleted";
    public const string StudentGroupChosen = "StudentGroupChosen";
    public const string FacultyUpdated = "FacultyUpdated";
    public const string GroupUpdated = "GroupUpdated";
    public const string CoursesAdvanced = "CoursesAdvanced";
    public const string ScheduleImported = "ScheduleImported";
    public const string ScheduleCopied = "ScheduleCopied";
    public const string AnnouncementUpdated = "AnnouncementUpdated";
    public const string ReportResolved = "ReportResolved";
    public const string ReportDismissed = "ReportDismissed";
    public const string PasswordChanged = "PasswordChanged";
    public const string EmailChanged = "EmailChanged";
    public const string AccountDeleted = "AccountDeleted";
    public const string UserApproved = "UserApproved";
    public const string UserRejected = "UserRejected";
    public const string UserBlocked = "UserBlocked";
    public const string UserUnblocked = "UserUnblocked";
    public const string UserGroupChanged = "UserGroupChanged";
    public const string AdminGranted = "AdminGranted";
    public const string AdminRevoked = "AdminRevoked";
    public const string GroupRequestApproved = "GroupRequestApproved";
    public const string GroupRequestRejected = "GroupRequestRejected";
    public const string CourseUpdated = "CourseUpdated";
    public const string AssignmentUpdated = "AssignmentUpdated";
    public const string TwoFactorEnabled = "TwoFactorEnabled";
    public const string TwoFactorDisabled = "TwoFactorDisabled";
    public const string RecoveryCodesRegenerated = "RecoveryCodesRegenerated";
    public const string SiteContentUpdated = "SiteContentUpdated";
    public const string SiteContentDeleted = "SiteContentDeleted";

    /// <summary>Admin panelindəki filtr siyahısı.</summary>
    public static readonly string[] All =
    {
        FacultyCreated, FacultyUpdated, FacultyDeleted, GroupCreated, GroupUpdated, GroupDeleted, CoursesAdvanced,
        SemesterUpdated, HolidayCreated, HolidayDeleted,
        LessonCreated, LessonUpdated, LessonDeleted, ScheduleImported, ScheduleCopied,
        AnnouncementUpdated, AnnouncementDeleted, AnnouncementPinned, AnnouncementUnpinned, ReportResolved, ReportDismissed,
        UserRegistered, UserApproved, UserRejected, UserBlocked, UserUnblocked, UserGroupChanged, AdminGranted, AdminRevoked,
        StudentGroupChosen, GroupRequestApproved, GroupRequestRejected,
        PasswordReset, PasswordChanged, EmailChanged, AccountDeleted,
        TwoFactorEnabled, TwoFactorDisabled, RecoveryCodesRegenerated,
        TeacherCreated, TeacherInvited, TeacherDeleted,
        CourseCreated, CourseUpdated, CourseDeleted, MaterialUploaded, MaterialDeleted,
        AssignmentCreated, AssignmentUpdated, AssignmentDeleted, SubmissionReviewed,
        SiteContentUpdated, SiteContentDeleted
    };
}

public class AuditQuery
{
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
    public string? Action { get; set; }
}
