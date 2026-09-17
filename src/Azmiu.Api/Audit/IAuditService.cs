using Azmiu.Shared.Dtos;
using Azmiu.Shared.Dtos.Admin;

namespace Azmiu.Api.Audit;

public interface IAuditService
{
    /// <summary>Cari sorğunun istifadəçisi adından qeyd yazır.</summary>
    Task LogAsync(string action, string? entityType = null, string? entityId = null, string? details = null, CancellationToken ct = default);

    /// <summary>Aktyor açıq göstərilir — hələ autentifikasiya olunmamış axınlar (qeydiyyat, parol bərpası) üçün.</summary>
    Task LogForAsync(Guid? actorId, string actorName, string action, string? entityType = null, string? entityId = null, string? details = null, CancellationToken ct = default);

    Task<PagedResult<AuditLogDto>> QueryAsync(int page, int pageSize, string? action = null, CancellationToken ct = default);
}
