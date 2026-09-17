namespace Azmiu.Api.Hosting;

/// <summary>
/// V7 kimi: <c>--migrate-only</c> miqrasiya + rol/admin seed edib çıxır (Azure-da migrate job, Docker-də ayrıca servis),
/// <c>--bootstrap-admin</c> isə yalnız admin hesabını yaradır. Adi rejimdə API startda miqrasiya etmir
/// (produksiyada <c>Database:MigrateOnStartup=false</c>).
/// </summary>
public enum HostRunMode
{
    Normal,
    MigrateOnly,
    BootstrapAdmin
}

public static class HostRunModeParser
{
    public const string MigrateOnlyArg = "--migrate-only";
    public const string BootstrapAdminArg = "--bootstrap-admin";

    public static HostRunMode Parse(string[] args)
    {
        if (args.Contains(MigrateOnlyArg, StringComparer.OrdinalIgnoreCase))
            return HostRunMode.MigrateOnly;
        if (args.Contains(BootstrapAdminArg, StringComparer.OrdinalIgnoreCase))
            return HostRunMode.BootstrapAdmin;
        return HostRunMode.Normal;
    }

    /// <summary>Rejim arqumentləri WebApplication-a ötürülmür — orada naməlum arqument kimi konfiqurasiyanı pozardı.</summary>
    public static string[] StripModeArgs(string[] args) =>
        args.Where(a => !a.Equals(MigrateOnlyArg, StringComparison.OrdinalIgnoreCase)
                        && !a.Equals(BootstrapAdminArg, StringComparison.OrdinalIgnoreCase)).ToArray();
}
