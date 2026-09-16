using Microsoft.AspNetCore.DataProtection;

namespace Azmiu.Api.Hosting;

/// <summary>
/// V7-dəki kimi: açarlar restartdan sonra da qalmalıdır. Əks halda təsdiq linkləri, sıfırlama kodları
/// və outbox-da şifrələnmiş işlər oxunmaz olur.
/// </summary>
public static class DataProtectionSetup
{
    public static IServiceCollection AddAzmiuDataProtection(
        this IServiceCollection services, IConfiguration configuration, IHostEnvironment env)
    {
        var dp = services.AddDataProtection().SetApplicationName("Azmiu.Api");

        var fileSystemPath = configuration["DataProtection:FileSystemPath"];
        if (!string.IsNullOrWhiteSpace(fileSystemPath))
        {
            dp.PersistKeysToFileSystem(new DirectoryInfo(fileSystemPath));
            return services;
        }

        // Development-də açarlar istifadəçi profilində saxlanılır — əlavə ayar lazım deyil.
        if (!env.IsDevelopment() && !(configuration.GetValue<bool?>("DataProtection:AllowEphemeralKeys") ?? false))
        {
            throw new InvalidOperationException(
                "DataProtection:FileSystemPath produksiya mühitində təyin olunmalıdır (davamlı disk, məs. Docker volume) — " +
                "əks halda açarlar hər restartda itir: təsdiq linkləri, sıfırlama kodları və gözləyən məktublar etibarsız olur. " +
                "Şüurlu istisna üçün DataProtection:AllowEphemeralKeys=true qoyun.");
        }

        return services;
    }
}
