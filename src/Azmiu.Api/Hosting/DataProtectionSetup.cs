using Azure.Identity;
using Microsoft.AspNetCore.DataProtection;

namespace Azmiu.Api.Hosting;

/// <summary>
/// V7-dəki kimi: açarlar restartdan sonra da qalmalıdır. Əks halda təsdiq linkləri, sıfırlama kodları
/// və outbox-da şifrələnmiş işlər oxunmaz olur.
/// Azure-da açarlar Blob-da saxlanılır və Key Vault açarı ilə sarılır (managed identity), Docker-də isə volume-da.
/// </summary>
public static class DataProtectionSetup
{
    public static IServiceCollection AddAzmiuDataProtection(
        this IServiceCollection services, IConfiguration configuration, IHostEnvironment env, string appName = "Azmiu.Api")
    {
        var dp = services.AddDataProtection().SetApplicationName(appName);

        var blobUri = configuration["DataProtection:BlobUri"];
        if (!string.IsNullOrWhiteSpace(blobUri))
        {
            var credential = new DefaultAzureCredential();
            dp.PersistKeysToAzureBlobStorage(new Uri(blobUri), credential);

            var keyVaultKeyUri = configuration["DataProtection:KeyVaultKeyUri"];
            if (!string.IsNullOrWhiteSpace(keyVaultKeyUri))
                dp.ProtectKeysWithAzureKeyVault(new Uri(keyVaultKeyUri), credential);
            return services;
        }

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
                "DataProtection:BlobUri (Azure) və ya DataProtection:FileSystemPath (Docker volume) produksiya mühitində təyin olunmalıdır — " +
                "əks halda açarlar hər restartda itir: təsdiq linkləri, sıfırlama kodları və gözləyən məktublar etibarsız olur. " +
                "Şüurlu istisna üçün DataProtection:AllowEphemeralKeys=true qoyun.");
        }

        return services;
    }
}
