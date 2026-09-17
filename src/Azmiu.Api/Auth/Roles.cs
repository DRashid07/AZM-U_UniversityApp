namespace Azmiu.Api.Auth;

public static class Roles
{
    public const string Admin = "Admin";

    /// <summary>Müəllim hesabını yalnız admin yaradır — qeydiyyat forması ilə bu rola düşmək olmur.</summary>
    public const string Teacher = "Teacher";

    public const string Student = "Student";

    public static readonly string[] All = { Admin, Teacher, Student };
}
