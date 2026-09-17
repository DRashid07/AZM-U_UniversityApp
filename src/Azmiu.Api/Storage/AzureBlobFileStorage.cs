using Azure;
using Azure.Identity;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Microsoft.Extensions.Options;

namespace Azmiu.Api.Storage;

/// <summary>
/// Azure Blob anbarı (managed identity). Fayllar konteynerdə privatdır və SAS linki verilmir —
/// yükləmə sorğusu həmişə API-dən keçir, ona görə icazə hər dəfə yenidən yoxlanılır.
/// </summary>
public class AzureBlobFileStorage : IFileStorage
{
    private readonly BlobContainerClient _container;

    public AzureBlobFileStorage(IOptions<FileStorageOptions> options)
    {
        var blob = options.Value.Blob;

        BlobServiceClient service;
        if (!string.IsNullOrWhiteSpace(blob.ConnectionString))
            service = new BlobServiceClient(blob.ConnectionString);
        else if (!string.IsNullOrWhiteSpace(blob.ServiceUri))
            service = new BlobServiceClient(new Uri(blob.ServiceUri), new DefaultAzureCredential());
        else
            throw new InvalidOperationException(
                "Storage:Blob:ServiceUri və ya Storage:Blob:ConnectionString təyin olunmalıdır.");

        _container = service.GetBlobContainerClient(blob.Container);
    }

    public string ProviderName => "AzureBlob";

    private BlobClient Blob(string relativePath)
    {
        if (!StoragePaths.IsSafe(relativePath))
            throw new ArgumentException("Yanlış fayl yolu.", nameof(relativePath));

        return _container.GetBlobClient(relativePath);
    }

    public async Task SaveAsync(string relativePath, Stream content, string contentType, CancellationToken ct = default)
    {
        await _container.CreateIfNotExistsAsync(cancellationToken: ct);
        await Blob(relativePath).UploadAsync(content, new BlobUploadOptions
        {
            HttpHeaders = new BlobHttpHeaders { ContentType = contentType }
        }, ct);
    }

    public async Task<Stream> OpenReadAsync(string relativePath, CancellationToken ct = default)
    {
        try
        {
            return await Blob(relativePath).OpenReadAsync(new BlobOpenReadOptions(allowModifications: false)
            {
                BufferSize = 1024 * 1024
            }, ct);
        }
        catch (RequestFailedException ex) when (ex.Status == 404)
        {
            throw new FileNotFoundException("Fayl tapılmadı.", relativePath, ex);
        }
    }

    public async Task<bool> ExistsAsync(string relativePath, CancellationToken ct = default) =>
        (await Blob(relativePath).ExistsAsync(ct)).Value;

    public async Task DeleteAsync(string relativePath, CancellationToken ct = default) =>
        await Blob(relativePath).DeleteIfExistsAsync(cancellationToken: ct);

    public async Task DeletePrefixAsync(string prefix, CancellationToken ct = default)
    {
        var normalized = prefix.EndsWith('/') ? prefix : prefix + "/";
        await foreach (var item in _container.GetBlobsAsync(BlobTraits.None, BlobStates.None, normalized, ct))
            await _container.DeleteBlobIfExistsAsync(item.Name, cancellationToken: ct);
    }

    public async Task<bool> IsHealthyAsync(CancellationToken ct = default)
    {
        try
        {
            await _container.CreateIfNotExistsAsync(cancellationToken: ct);
            return true;
        }
        catch
        {
            return false;
        }
    }
}
