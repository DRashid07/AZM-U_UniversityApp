namespace Azmiu.Api.Storage;

/// <summary>
/// Bulud fayllarının saxlandığı yer. Development və Docker-də disk (volume), Azure-da Blob konteyneri
/// (managed identity ilə). V7-nin <c>Storage</c> bölməsi ilə eyni adlanır.
/// </summary>
public class FileStorageOptions
{
    public const string SectionName = "Storage";

    public string Provider { get; set; } = "Local";

    /// <summary>
    /// Produksiyada disk anbarı standart olaraq qəbul olunmur (konteyner yenidən qalxanda fayllar itir).
    /// Docker-də volume ilə işləyəndə bu açıq şəkildə true qoyulur.
    /// </summary>
    public bool AllowLocalInProduction { get; set; }

    public LocalOptions Local { get; set; } = new();

    public BlobOptions Blob { get; set; } = new();

    public bool UseAzureBlob => string.Equals(Provider, "AzureBlob", StringComparison.OrdinalIgnoreCase);

    public class LocalOptions
    {
        /// <summary>Boş qalsa tətbiqin qovluğundakı <c>uploads</c> işlədilir (yalnız development üçün uyğundur).</summary>
        public string? Path { get; set; }
    }

    public class BlobOptions
    {
        /// <summary>Məs. <c>https://azmiustorage.blob.core.windows.net</c> — managed identity ilə.</summary>
        public string? ServiceUri { get; set; }

        /// <summary>Yalnız lokal sınaq üçün (Azurite). Produksiyada ServiceUri + managed identity işlədilir.</summary>
        public string? ConnectionString { get; set; }

        public string Container { get; set; } = "cloud";
    }
}
