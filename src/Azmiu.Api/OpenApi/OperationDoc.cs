namespace Azmiu.Api.OpenApi;

/// <summary>Bir endpoint-in sənəd mətni: başlıq, izah və status kodlarının mənası.</summary>
public sealed record OperationDoc
{
    public required string Id { get; init; }
    public required string Tag { get; init; }
    public required string Summary { get; init; }
    public string? Description { get; init; }
    public IReadOnlyDictionary<int, string>? Responses { get; init; }

    /// <summary>Avtomatik yaranan, amma real olmayan status kodları (məsələn, 204 qaytaran əməliyyatdakı 200).</summary>
    public int[]? Remove { get; init; }

    public bool Deprecated { get; init; }
}
