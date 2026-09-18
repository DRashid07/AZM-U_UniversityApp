using Azmiu.Api.Data;
using Azmiu.Api.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Azmiu.Api.Auth;

public sealed record RefreshRotationResult(bool Succeeded, ApplicationUser? User, string? RefreshToken, string? Error)
{
    public static RefreshRotationResult Success(ApplicationUser user, string token) => new(true, user, token, null);
    public static RefreshRotationResult Fail(string error) => new(false, null, null, error);
}

public interface IRefreshTokenService
{
    Task<string> CreateAsync(ApplicationUser user, string? ip, CancellationToken ct = default);
    Task<RefreshRotationResult> RotateAsync(string rawToken, string? ip, CancellationToken ct = default);
    Task RevokeAsync(string rawToken, string? ip, CancellationToken ct = default);
    Task RevokeAllForUserAsync(Guid userId, string? ip, string reason, CancellationToken ct = default);
}

public class RefreshTokenService : IRefreshTokenService
{
    private readonly AppDbContext _db;
    private readonly ITokenService _tokens;
    private readonly JwtOptions _options;

    public RefreshTokenService(AppDbContext db, ITokenService tokens, IOptions<JwtOptions> options)
    {
        _db = db;
        _tokens = tokens;
        _options = options.Value;
    }

    public async Task<string> CreateAsync(ApplicationUser user, string? ip, CancellationToken ct = default)
    {
        var raw = _tokens.GenerateRefreshToken();
        _db.RefreshTokens.Add(new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            TokenHash = _tokens.HashToken(raw),
            ExpiresAt = DateTime.UtcNow.AddDays(_options.RefreshTokenDays),
            CreatedAt = DateTime.UtcNow,
            CreatedByIp = ip
        });

        await _db.SaveChangesAsync(ct);
        return raw;
    }

    public async Task<RefreshRotationResult> RotateAsync(string rawToken, string? ip, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(rawToken))
            return RefreshRotationResult.Fail("Refresh token tələb olunur.");

        var hash = _tokens.HashToken(rawToken);
        var stored = await _db.RefreshTokens
            .Include(t => t.User)
            .FirstOrDefaultAsync(t => t.TokenHash == hash, ct);

        if (stored?.User is null)
            return RefreshRotationResult.Fail("Yanlış refresh token.");

        if (stored.IsRevoked)
        {
            // Rotasiya ilə əvəzlənmiş token ikinci dəfə gəlirsə, onu başqası da işlədir (oğurluq) — bütün sessiyalar bağlanır.
            // Çıxış, şifrə dəyişikliyi və ya blokla ləğv edilmiş token isə sadəcə keçmir: əks halda şifrəni dəyişən
            // istifadəçinin köhnə cihazı refresh edəndə təzə açılmış sessiyası da bağlanardı.
            if (stored.ReplacedByTokenHash is not null)
            {
                await RevokeAllForUserAsync(stored.UserId, ip, "Ləğv olunmuş token təkrar istifadə edildi.", ct);
                return RefreshRotationResult.Fail("Refresh token təkrar istifadə aşkarlandı.");
            }

            return RefreshRotationResult.Fail("Sessiya bağlanıb. Yenidən daxil olun.");
        }

        if (stored.IsExpired)
            return RefreshRotationResult.Fail("Refresh tokenin vaxtı bitib.");

        var newRaw = _tokens.GenerateRefreshToken();
        var newHash = _tokens.HashToken(newRaw);

        stored.RevokedAt = DateTime.UtcNow;
        stored.RevokedByIp = ip;
        stored.ReplacedByTokenHash = newHash;
        stored.ReasonRevoked = "Rotasiya.";

        _db.RefreshTokens.Add(new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = stored.UserId,
            TokenHash = newHash,
            ExpiresAt = DateTime.UtcNow.AddDays(_options.RefreshTokenDays),
            CreatedAt = DateTime.UtcNow,
            CreatedByIp = ip
        });

        await _db.SaveChangesAsync(ct);
        return RefreshRotationResult.Success(stored.User, newRaw);
    }

    public async Task RevokeAsync(string rawToken, string? ip, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(rawToken))
            return;

        var hash = _tokens.HashToken(rawToken);
        var stored = await _db.RefreshTokens.FirstOrDefaultAsync(t => t.TokenHash == hash, ct);
        if (stored is null || !stored.IsActive)
            return;

        stored.RevokedAt = DateTime.UtcNow;
        stored.RevokedByIp = ip;
        stored.ReasonRevoked = "İstifadəçi çıxış etdi.";
        await _db.SaveChangesAsync(ct);
    }

    public async Task RevokeAllForUserAsync(Guid userId, string? ip, string reason, CancellationToken ct = default)
    {
        var active = await _db.RefreshTokens
            .Where(t => t.UserId == userId && t.RevokedAt == null)
            .ToListAsync(ct);

        foreach (var token in active)
        {
            token.RevokedAt = DateTime.UtcNow;
            token.RevokedByIp = ip;
            token.ReasonRevoked = reason;
        }

        await _db.SaveChangesAsync(ct);
    }
}
