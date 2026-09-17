using Microsoft.Extensions.Options;

namespace Azmiu.Api.Storage;

/// <summary>Development və Docker üçün disk anbarı (Docker-də volume-a baxır).</summary>
public class LocalFileStorage : IFileStorage
{
    private readonly string _root;

    public LocalFileStorage(IOptions<FileStorageOptions> options, IHostEnvironment env)
    {
        var configured = options.Value.Local.Path;
        _root = string.IsNullOrWhiteSpace(configured)
            ? Path.Combine(env.ContentRootPath, "uploads")
            : Path.GetFullPath(configured);

        Directory.CreateDirectory(_root);
    }

    public string ProviderName => "Local";

    public string Root => _root;

    private string FullPath(string relativePath)
    {
        if (!StoragePaths.IsSafe(relativePath))
            throw new ArgumentException("Yanlış fayl yolu.", nameof(relativePath));

        return Path.Combine(_root, relativePath.Replace('/', Path.DirectorySeparatorChar));
    }

    public async Task SaveAsync(string relativePath, Stream content, string contentType, CancellationToken ct = default)
    {
        var fullPath = FullPath(relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);

        await using var file = File.Create(fullPath);
        await content.CopyToAsync(file, ct);
    }

    public Task<Stream> OpenReadAsync(string relativePath, CancellationToken ct = default)
    {
        var fullPath = FullPath(relativePath);
        if (!File.Exists(fullPath))
            throw new FileNotFoundException("Fayl tapılmadı.", relativePath);

        Stream stream = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read,
            bufferSize: 81920, useAsync: true);
        return Task.FromResult(stream);
    }

    public Task<bool> ExistsAsync(string relativePath, CancellationToken ct = default) =>
        Task.FromResult(File.Exists(FullPath(relativePath)));

    public Task DeleteAsync(string relativePath, CancellationToken ct = default)
    {
        try
        {
            var fullPath = FullPath(relativePath);
            if (File.Exists(fullPath))
                File.Delete(fullPath);
        }
        catch (IOException)
        {
            // Fayl kilidlidirsə qeyd artıq bazadan silinib — növbəti təmizləmədə gedəcək.
        }
        catch (UnauthorizedAccessException)
        {
        }

        return Task.CompletedTask;
    }

    public Task DeletePrefixAsync(string prefix, CancellationToken ct = default)
    {
        var directory = FullPath(prefix);
        if (Directory.Exists(directory))
        {
            try
            {
                Directory.Delete(directory, recursive: true);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }

        return Task.CompletedTask;
    }

    /// <summary>
    /// Qovluğun mövcudluğu kifayət deyil: Docker-də volume root-a məxsus ola bilər və tətbiq ora yaza bilmir.
    /// Ona görə yoxlama real yazma cəhdidir — startup probe belə mühiti buraxmasın.
    /// </summary>
    public async Task<bool> IsHealthyAsync(CancellationToken ct = default)
    {
        var probe = Path.Combine(_root, $".health-{Guid.NewGuid():N}");
        try
        {
            Directory.CreateDirectory(_root);
            await File.WriteAllBytesAsync(probe, Array.Empty<byte>(), ct);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
        finally
        {
            try { File.Delete(probe); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }
}
