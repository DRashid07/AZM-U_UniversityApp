using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Caching.Memory;
using Npgsql;

namespace Azmiu.Web.Auth;

/// <summary>
/// V7-dəki kimi: sessiya tokenləri API ilə eyni PostgreSQL bazasında, ayrıca sxemdə saxlanılır —
/// Web restart olanda və ya yeni revision qalxanda istifadəçilər çıxış etmir.
/// Tokenlər Data Protection ilə şifrələnir; bazaya çıxış olan biri də onları oxuya bilmir.
/// </summary>
public class PostgresTokenStore : ITokenStore
{
    private const string TableSql = """
        CREATE SCHEMA IF NOT EXISTS azmiu_web;
        CREATE TABLE IF NOT EXISTS azmiu_web.session_tokens (
            session_id text PRIMARY KEY,
            payload text NOT NULL,
            expires_at timestamptz NOT NULL,
            updated_at timestamptz NOT NULL
        );
        CREATE INDEX IF NOT EXISTS ix_session_tokens_expires_at
            ON azmiu_web.session_tokens (expires_at);
        """;

    // Cookie 7 gündür (sürüşən) — token bir gün artıq yaşayır ki, cookie-dən əvvəl bitməsin.
    private static readonly TimeSpan Lifetime = TimeSpan.FromDays(8);
    // Bir səhifədə bir neçə API çağırışı olur: hər biri üçün bazaya getməmək üçün qısa yaddaş keşi.
    private static readonly TimeSpan CacheTtl = TimeSpan.FromSeconds(30);

    private readonly NpgsqlDataSource _dataSource;
    private readonly IDataProtector _protector;
    private readonly IMemoryCache _cache;
    private readonly SemaphoreSlim _initLock = new(1, 1);
    private volatile bool _initialized;

    public PostgresTokenStore(NpgsqlDataSource dataSource, IDataProtectionProvider dataProtection, IMemoryCache cache)
    {
        _dataSource = dataSource;
        _protector = dataProtection.CreateProtector("Azmiu.Web.TokenStore.v1");
        _cache = cache;
    }

    private static string CacheKey(string sessionId) => $"pgtokens:{sessionId}";

    private async Task EnsureInitializedAsync(CancellationToken ct)
    {
        if (_initialized)
            return;

        await _initLock.WaitAsync(ct);
        try
        {
            if (_initialized)
                return;

            await using var cmd = _dataSource.CreateCommand(TableSql);
            await cmd.ExecuteNonQueryAsync(ct);
            _initialized = true;
        }
        finally
        {
            _initLock.Release();
        }
    }

    public async Task SaveAsync(string sessionId, TokenSet tokens, CancellationToken ct = default)
    {
        await EnsureInitializedAsync(ct);

        var payload = _protector.Protect(JsonSerializer.Serialize(tokens));
        await using var cmd = _dataSource.CreateCommand("""
            INSERT INTO azmiu_web.session_tokens (session_id, payload, expires_at, updated_at)
            VALUES ($1, $2, $3, now())
            ON CONFLICT (session_id)
            DO UPDATE SET payload = EXCLUDED.payload, expires_at = EXCLUDED.expires_at, updated_at = now()
            """);
        cmd.Parameters.AddWithValue(sessionId);
        cmd.Parameters.AddWithValue(payload);
        cmd.Parameters.AddWithValue(DateTimeOffset.UtcNow.Add(Lifetime));
        await cmd.ExecuteNonQueryAsync(ct);

        _cache.Set(CacheKey(sessionId), tokens, CacheTtl);
    }

    public async Task<TokenSet?> GetAsync(string sessionId, CancellationToken ct = default)
    {
        if (_cache.TryGetValue(CacheKey(sessionId), out TokenSet? cached))
            return cached;

        await EnsureInitializedAsync(ct);

        await using var cmd = _dataSource.CreateCommand("""
            SELECT payload FROM azmiu_web.session_tokens
            WHERE session_id = $1 AND expires_at > now()
            """);
        cmd.Parameters.AddWithValue(sessionId);
        if (await cmd.ExecuteScalarAsync(ct) is not string payload)
            return null;

        try
        {
            var tokens = JsonSerializer.Deserialize<TokenSet>(_protector.Unprotect(payload));
            if (tokens is not null)
                _cache.Set(CacheKey(sessionId), tokens, CacheTtl);
            return tokens;
        }
        catch (Exception ex) when (ex is System.Security.Cryptography.CryptographicException or JsonException)
        {
            // Açar dəyişibsə (və ya yazı pozulubsa) sessiya bərpa olunmur — istifadəçi yenidən daxil olur.
            await RemoveAsync(sessionId, ct);
            return null;
        }
    }

    public async Task RemoveAsync(string sessionId, CancellationToken ct = default)
    {
        _cache.Remove(CacheKey(sessionId));
        await EnsureInitializedAsync(ct);

        await using var cmd = _dataSource.CreateCommand("DELETE FROM azmiu_web.session_tokens WHERE session_id = $1");
        cmd.Parameters.AddWithValue(sessionId);
        await cmd.ExecuteNonQueryAsync(ct);
    }

    public async Task CleanupExpiredAsync(CancellationToken ct = default)
    {
        await EnsureInitializedAsync(ct);
        await using var cmd = _dataSource.CreateCommand("DELETE FROM azmiu_web.session_tokens WHERE expires_at <= now()");
        await cmd.ExecuteNonQueryAsync(ct);
    }

    public async Task<bool> IsHealthyAsync(CancellationToken ct = default)
    {
        try
        {
            await EnsureInitializedAsync(ct);
            await using var cmd = _dataSource.CreateCommand("SELECT 1");
            await cmd.ExecuteScalarAsync(ct);
            return true;
        }
        catch (Exception ex) when (ex is NpgsqlException or InvalidOperationException or TimeoutException)
        {
            return false;
        }
    }
}

public class TokenStoreCleanupService : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromHours(6);

    private readonly ITokenStore _store;
    private readonly ILogger<TokenStoreCleanupService> _logger;

    public TokenStoreCleanupService(ITokenStore store, ILogger<TokenStoreCleanupService> logger)
    {
        _store = store;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (_store is not PostgresTokenStore postgres)
            return;

        using var timer = new PeriodicTimer(Interval);
        do
        {
            try
            {
                await postgres.CleanupExpiredAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Vaxtı bitmiş sessiya tokenləri silinmədi.");
            }
        }
        while (await WaitAsync(timer, stoppingToken));
    }

    private static async Task<bool> WaitAsync(PeriodicTimer timer, CancellationToken ct)
    {
        try
        {
            return await timer.WaitForNextTickAsync(ct);
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }
}
