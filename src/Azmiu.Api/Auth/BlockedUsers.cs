using Azmiu.Api.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace Azmiu.Api.Auth;

/// <summary>
/// Admin bloku access tokenin ömrünü (15 dəq) gözləmir: hər sorğuda istifadəçinin bloklanıb-bloklanmadığı yoxlanılır.
/// Nəticə bir dəqiqəlik keşlənir, bloklayanda və blokdan çıxaranda isə dərhal silinir.
/// </summary>
public sealed class BlockedUsers
{
    private static readonly TimeSpan CacheFor = TimeSpan.FromMinutes(1);

    private readonly IMemoryCache _cache;
    private readonly IServiceScopeFactory _scopes;

    public BlockedUsers(IMemoryCache cache, IServiceScopeFactory scopes)
    {
        _cache = cache;
        _scopes = scopes;
    }

    private static string Key(Guid userId) => $"blocked:{userId:N}";

    public async Task<bool> IsBlockedAsync(Guid userId, CancellationToken ct = default)
    {
        if (_cache.TryGetValue(Key(userId), out bool cached))
            return cached;

        using var scope = _scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var blocked = await db.Users.AsNoTracking().AnyAsync(u => u.Id == userId && u.IsBlocked, ct);

        _cache.Set(Key(userId), blocked, CacheFor);
        return blocked;
    }

    public void Forget(Guid userId) => _cache.Remove(Key(userId));
}
