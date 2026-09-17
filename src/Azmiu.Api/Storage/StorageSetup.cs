using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

namespace Azmiu.Api.Storage;

public static class StorageSetup
{
    public static IServiceCollection AddAzmiuFileStorage(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<FileStorageOptions>(configuration.GetSection(FileStorageOptions.SectionName));

        var options = configuration.GetSection(FileStorageOptions.SectionName).Get<FileStorageOptions>() ?? new FileStorageOptions();
        if (options.UseAzureBlob)
            services.AddSingleton<IFileStorage, AzureBlobFileStorage>();
        else
            services.AddSingleton<IFileStorage, LocalFileStorage>();

        return services;
    }
}

/// <summary>
/// Anbar əlçatmazdırsa bulud işləmir: yeni revision startup probu keçmir və trafik köhnədə qalır
/// (yanlış Blob ünvanı və ya itmiş volume ilə işə düşməsin).
/// </summary>
public class StorageHealthCheck : IHealthCheck
{
    private readonly IFileStorage _storage;

    public StorageHealthCheck(IFileStorage storage) => _storage = storage;

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken ct = default)
    {
        try
        {
            return await _storage.IsHealthyAsync(ct)
                ? HealthCheckResult.Healthy($"Anbar: {_storage.ProviderName}")
                : HealthCheckResult.Unhealthy($"Fayl anbarı əlçatmazdır ({_storage.ProviderName}).");
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy($"Fayl anbarı yoxlanmadı ({_storage.ProviderName}).", ex);
        }
    }
}
