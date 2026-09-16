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
    Student = 1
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
