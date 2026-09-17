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
    public const string TwoFactorEnabled = "TwoFactorEnabled";
    public const string TwoFactorDisabled = "TwoFactorDisabled";
    public const string RecoveryCodesRegenerated = "RecoveryCodesRegenerated";

    /// <summary>Admin panelindəki filtr siyahısı.</summary>
    public static readonly string[] All =
    {
        FacultyCreated, FacultyDeleted, GroupCreated, GroupDeleted, SemesterUpdated,
        LessonCreated, LessonUpdated, LessonDeleted,
        AnnouncementDeleted, AnnouncementPinned, AnnouncementUnpinned,
        UserRegistered, PasswordReset,
        TwoFactorEnabled, TwoFactorDisabled, RecoveryCodesRegenerated,
        TeacherCreated, TeacherInvited, TeacherDeleted,
        CourseCreated, CourseDeleted, MaterialUploaded, MaterialDeleted,
        AssignmentCreated, AssignmentDeleted, SubmissionReviewed
    };
}

public class AuditQuery
{
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
    public string? Action { get; set; }
}
