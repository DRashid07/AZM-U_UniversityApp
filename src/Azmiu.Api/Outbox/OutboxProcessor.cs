using System.Text.Json;
using Azmiu.Api.Auth;
using Azmiu.Api.Data;
using Azmiu.Api.Email;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

namespace Azmiu.Api.Outbox;

/// <summary>
/// Outbox işlərini götürür və icra edir. Uğursuz iş artan fasilələrlə (30 s, 1 dəq, 2 dəq … ≤ 60 dəq)
/// yenidən cəhd edilir, <see cref="MaxAttempts"/> cəhddən sonra imtina edilir. Hər iş öz DI scope-unda işləyir;
/// məktubdan başqa işlər tranzaksiya daxilindədir — yarımçıq qeydiyyat bazada qalmır.
/// </summary>
public sealed class OutboxProcessor : BackgroundService
{
    public const int MaxAttempts = 8;

    private const int BatchSize = 20;
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan LockDuration = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan CleanupInterval = TimeSpan.FromHours(1);
    private static readonly TimeSpan KeepProcessed = TimeSpan.FromDays(7);
    private static readonly TimeSpan KeepAbandoned = TimeSpan.FromDays(30);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly OutboxSignal _signal;
    private readonly ILogger<OutboxProcessor> _logger;
    private DateTime _nextCleanup = DateTime.MinValue;

    public OutboxProcessor(IServiceScopeFactory scopeFactory, OutboxSignal signal, ILogger<OutboxProcessor> logger)
    {
        _scopeFactory = scopeFactory;
        _signal = signal;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                // İş varsa gözləmədən davam edirik: tranzaksiyada yaranan məktublar commit-dən sonra dərhal götürülür.
                if (await ProcessBatchAsync(stoppingToken) > 0)
                    continue;

                if (DateTime.UtcNow >= _nextCleanup)
                    await CleanupAsync(stoppingToken);

                await _signal.WaitAsync(PollInterval, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Outbox dövrəsi uğursuz oldu.");
                await Task.Delay(PollInterval, stoppingToken);
            }
        }
    }

    private async Task<int> ProcessBatchAsync(CancellationToken ct)
    {
        List<long> due;
        using (var scope = _scopeFactory.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var now = DateTime.UtcNow;
            due = await db.OutboxMessages
                .Where(m => m.ProcessedAt == null && !m.Abandoned && m.NextAttemptAt <= now &&
                            (m.LockedUntil == null || m.LockedUntil < now))
                .OrderBy(m => m.Id)
                .Select(m => m.Id)
                .Take(BatchSize)
                .ToListAsync(ct);
        }

        foreach (var id in due)
            await ProcessOneAsync(id, ct);

        return due.Count;
    }

    private async Task ProcessOneAsync(long id, CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var services = scope.ServiceProvider;
        var db = services.GetRequiredService<AppDbContext>();

        var message = await db.OutboxMessages.FirstOrDefaultAsync(m => m.Id == id, ct);
        var now = DateTime.UtcNow;
        if (message is null || message.ProcessedAt is not null || message.Abandoned ||
            message.NextAttemptAt > now || message.LockedUntil >= now)
            return;

        var protector = services.GetRequiredService<IDataProtectionProvider>().CreateProtector(OutboxWriter.ProtectorPurpose);

        try
        {
            if (message.Type == OutboxTypes.Email)
            {
                // SMTP-dən əvvəl işi götürdüyümüz yazılmalıdır: proses çöksə, məktub iki dəfə getməsin.
                message.LockedUntil = now.Add(LockDuration);
                message.Version = Guid.NewGuid();
                try
                {
                    await db.SaveChangesAsync(ct);
                }
                catch (DbUpdateConcurrencyException)
                {
                    return;
                }

                await HandleAsync(services, message.Type, protector.Unprotect(message.Payload), ct);
                Complete(message);
                await db.SaveChangesAsync(ct);
                return;
            }

            // Qalan işlər: götürmə, icra və tamamlanma bir tranzaksiyada — bazada yazma kilidi bir dəfə tutulur
            // (SQLite-da eyni anda gələn sorğular daha az gözləyir). İki instansiya eyni işi götürsə,
            // uduzanın bütün dəyişiklikləri geri qayıdır.
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            message.LockedUntil = now.Add(LockDuration);
            message.Version = Guid.NewGuid();
            await HandleAsync(services, message.Type, protector.Unprotect(message.Payload), ct);
            Complete(message);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // Dayanma zamanı kilid vaxtı bitəndə iş yenidən götürüləcək.
        }
        catch (DbUpdateConcurrencyException)
        {
            // İşi başqa instansiya götürüb.
        }
        catch (Exception ex)
        {
            await FailAsync(db, id, ex, ct);
        }
    }

    private static Task HandleAsync(IServiceProvider services, string type, string payload, CancellationToken ct) => type switch
    {
        OutboxTypes.Email => SendEmailAsync(services, Deserialize<EmailMessage>(payload), ct),
        OutboxTypes.Registration => services.GetRequiredService<IAuthService>()
            .CompleteRegistrationAsync(Deserialize<PendingRegistration>(payload), ct),
        OutboxTypes.PasswordResetRequest => services.GetRequiredService<IAuthService>()
            .IssuePasswordResetCodeAsync(Deserialize<PasswordResetRequestJob>(payload).Email, ct),
        _ => throw new InvalidOperationException($"Naməlum outbox tipi: {type}")
    };

    private static Task SendEmailAsync(IServiceProvider services, EmailMessage email, CancellationToken ct) =>
        services.GetRequiredService<IEmailSender>().SendAsync(email.ToEmail, email.Subject, email.HtmlBody, ct);

    private static T Deserialize<T>(string json) =>
        JsonSerializer.Deserialize<T>(json) ?? throw new InvalidOperationException("Outbox məlumatı boşdur.");

    private static void Complete(Entities.OutboxMessage message)
    {
        message.ProcessedAt = DateTime.UtcNow;
        message.Payload = string.Empty;
        message.LockedUntil = null;
        message.LastError = null;
        message.Version = Guid.NewGuid();
    }

    private async Task FailAsync(AppDbContext db, long id, Exception error, CancellationToken ct)
    {
        // Yarımçıq dəyişikliklər (tranzaksiya geri qaytarılıb) izlənməsin.
        db.ChangeTracker.Clear();
        var message = await db.OutboxMessages.FirstOrDefaultAsync(m => m.Id == id, ct);
        if (message is null)
            return;

        message.Attempts++;
        message.LastError = error.Message.Length <= 500 ? error.Message : error.Message[..500];
        message.LockedUntil = null;
        message.Version = Guid.NewGuid();

        if (message.Attempts >= MaxAttempts)
        {
            message.Abandoned = true;
            message.Payload = string.Empty;
            _logger.LogError(error, "Outbox işi {Id} ({Purpose}) {Attempts} cəhddən sonra dayandırıldı.",
                message.Id, message.Purpose, message.Attempts);
        }
        else
        {
            var delay = TimeSpan.FromSeconds(Math.Min(3600, 30 * Math.Pow(2, message.Attempts - 1)));
            message.NextAttemptAt = DateTime.UtcNow.Add(delay);
            _logger.LogWarning(error, "Outbox işi {Id} ({Purpose}) alınmadı, {Delay} sonra yenidən cəhd ediləcək.",
                message.Id, message.Purpose, delay);
        }

        await db.SaveChangesAsync(ct);
    }

    private async Task CleanupAsync(CancellationToken ct)
    {
        _nextCleanup = DateTime.UtcNow.Add(CleanupInterval);

        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var processedBefore = DateTime.UtcNow.Subtract(KeepProcessed);
        var abandonedBefore = DateTime.UtcNow.Subtract(KeepAbandoned);

        var removed = await db.OutboxMessages
            .Where(m => (m.ProcessedAt != null && m.ProcessedAt < processedBefore) ||
                        (m.Abandoned && m.CreatedAt < abandonedBefore))
            .ExecuteDeleteAsync(ct);

        if (removed > 0)
            _logger.LogInformation("Outbox-dan {Count} köhnə yazı silindi.", removed);
    }
}
