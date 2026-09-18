using System.Text.Json;
using Azmiu.Api.Data;
using Azmiu.Api.Email;
using Azmiu.Api.Entities;
using Microsoft.AspNetCore.DataProtection;

namespace Azmiu.Api.Outbox;

public static class OutboxTypes
{
    public const string Email = "Email";
    public const string Registration = "Registration";
    public const string PasswordResetRequest = "PasswordResetRequest";
}

/// <summary>Qeydiyyatın arxa planda tamamlanması üçün məlumat. Şifrə artıq heşlənib — açıq mətn saxlanılmır.</summary>
public sealed record PendingRegistration(
    string FullName, string Email, string? Phone, int GroupId, string PasswordHash, string? Ip);

public sealed record PasswordResetRequestJob(string Email);

public interface IOutboxWriter
{
    /// <summary>İşi bazaya yazır (SaveChanges) və emal edəni oyadır.</summary>
    Task EnqueueAsync<T>(string type, T payload, string purpose, CancellationToken ct = default);

    Task EnqueueEmailAsync(EmailMessage message, CancellationToken ct = default);

    /// <summary>Çoxlu məktub (məs. qrupun bütün tələbələrinə bildiriş) — bir SaveChanges ilə.</summary>
    Task EnqueueEmailsAsync(IReadOnlyCollection<EmailMessage> messages, CancellationToken ct = default);
}

public sealed class OutboxWriter : IOutboxWriter
{
    internal const string ProtectorPurpose = "Azmiu.Outbox.v1";

    private readonly AppDbContext _db;
    private readonly IDataProtector _protector;
    private readonly OutboxSignal _signal;

    public OutboxWriter(AppDbContext db, IDataProtectionProvider dataProtection, OutboxSignal signal)
    {
        _db = db;
        _protector = dataProtection.CreateProtector(ProtectorPurpose);
        _signal = signal;
    }

    public async Task EnqueueAsync<T>(string type, T payload, string purpose, CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        _db.OutboxMessages.Add(new OutboxMessage
        {
            Type = type,
            Purpose = purpose,
            Payload = _protector.Protect(JsonSerializer.Serialize(payload)),
            CreatedAt = now,
            NextAttemptAt = now
        });

        await _db.SaveChangesAsync(ct);

        // Tranzaksiya içindədirsə, emal edən yazını commit-dən sonra növbəti dövrədə görəcək.
        _signal.Notify();
    }

    public Task EnqueueEmailAsync(EmailMessage message, CancellationToken ct = default) =>
        EnqueueAsync(OutboxTypes.Email, message, message.Purpose, ct);

    public async Task EnqueueEmailsAsync(IReadOnlyCollection<EmailMessage> messages, CancellationToken ct = default)
    {
        if (messages.Count == 0)
            return;

        var now = DateTime.UtcNow;
        foreach (var message in messages)
        {
            _db.OutboxMessages.Add(new OutboxMessage
            {
                Type = OutboxTypes.Email,
                Purpose = message.Purpose,
                Payload = _protector.Protect(JsonSerializer.Serialize(message)),
                CreatedAt = now,
                NextAttemptAt = now
            });
        }

        await _db.SaveChangesAsync(ct);
        _signal.Notify();
    }
}

/// <summary>Yeni iş yazılanda emal edəni gözləmə fasiləsini bitirmədən oyadır.</summary>
public sealed class OutboxSignal
{
    private readonly SemaphoreSlim _semaphore = new(0, 1);

    public void Notify()
    {
        try
        {
            if (_semaphore.CurrentCount == 0)
                _semaphore.Release();
        }
        catch (SemaphoreFullException)
        {
        }
    }

    public Task<bool> WaitAsync(TimeSpan timeout, CancellationToken ct) => _semaphore.WaitAsync(timeout, ct);
}
