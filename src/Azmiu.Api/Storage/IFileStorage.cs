namespace Azmiu.Api.Storage;

/// <summary>
/// Bulud fayllarının anbarı. V7-nin <c>IMediaStorage</c>-ının kiçildilmiş variantıdır: burada video emalı,
/// SAS linkləri və birbaşa yükləmə yoxdur — fayllar həmişə API-dən keçir, çünki API daxili ingress-dədir
/// və sənədləri yalnız icazəsi olan görməlidir.
/// </summary>
public interface IFileStorage
{
    string ProviderName { get; }

    Task SaveAsync(string relativePath, Stream content, string contentType, CancellationToken ct = default);

    Task<Stream> OpenReadAsync(string relativePath, CancellationToken ct = default);

    Task<bool> ExistsAsync(string relativePath, CancellationToken ct = default);

    Task DeleteAsync(string relativePath, CancellationToken ct = default);

    /// <summary>Fənn və ya tapşırıq silinəndə onun bütün faylları birlikdə gedir.</summary>
    Task DeletePrefixAsync(string prefix, CancellationToken ct = default);

    Task<bool> IsHealthyAsync(CancellationToken ct = default);
}
