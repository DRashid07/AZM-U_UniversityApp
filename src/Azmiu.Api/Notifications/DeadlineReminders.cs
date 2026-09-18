using Azmiu.Api.Data;
using Azmiu.Api.Email;
using Azmiu.Shared.Academic;
using Azmiu.Shared.Dtos.Notifications;
using Microsoft.EntityFrameworkCore;

namespace Azmiu.Api.Notifications;

/// <summary>
/// «Son tarixə 24 saat qaldı»: işini hələ göndərməmiş tələbələrə bildiriş və məktub. Hər tapşırıq üçün bir dəfə
/// (<c>ReminderSentAt</c>); müəllim son tarixi dəyişəndə yenidən gedir.
/// </summary>
public class DeadlineReminders
{
    public static readonly TimeSpan Window = TimeSpan.FromHours(24);

    /// <summary>Oxunmuş bildirişlər bu qədər saxlanılır — zəngin siyahısı sonsuz böyüməsin.</summary>
    public static readonly TimeSpan ReadRetention = TimeSpan.FromDays(90);

    private readonly AppDbContext _db;
    private readonly INotificationService _notifications;
    private readonly ILogger<DeadlineReminders> _logger;

    public DeadlineReminders(AppDbContext db, INotificationService notifications, ILogger<DeadlineReminders> logger)
    {
        _db = db;
        _notifications = notifications;
        _logger = logger;
    }

    /// <returns>Xatırlatma göndərilən tapşırıqların sayı.</returns>
    public async Task<int> RunAsync(DateTime nowUtc, CancellationToken ct = default)
    {
        var due = await _db.Assignments
            .Where(a => a.ReminderSentAt == null && a.DueAt > nowUtc && a.DueAt <= nowUtc + Window)
            .Select(a => new { a.Id, a.Title, a.DueAt, a.Course!.GroupId, a.Course.Subject })
            .ToListAsync(ct);

        foreach (var assignment in due)
        {
            var submitted = await _db.Submissions
                .Where(s => s.AssignmentId == assignment.Id)
                .Select(s => s.StudentId)
                .ToListAsync(ct);

            var waiting = (await _notifications.GroupStudentsAsync(assignment.GroupId, ct)).Except(submitted).ToList();
            var dueText = FormatBaku(assignment.DueAt);

            await _notifications.NotifyAsync(waiting, new NotificationMessage(
                NotificationTypes.Deadline,
                "Son tarix yaxınlaşır",
                $"«{assignment.Subject}» — «{assignment.Title}» sərbəst işinin son tarixi {dueText}. İşiniz hələ göndərilməyib.",
                "/cloud",
                "Buluda keç",
                new[]
                {
                    $"<strong>{EmailTemplate.Encode(assignment.Subject)}</strong> fənnindən «{EmailTemplate.Encode(assignment.Title)}» sərbəst işinin son tarixinə 24 saatdan az qalıb: <strong>{dueText}</strong>.",
                    "İşiniz hələ göndərilməyib. Son tarixdən sonra portal işi qəbul etmir."
                }), NotificationEmail.IfEnabled, ct);

            await _db.Assignments
                .Where(a => a.Id == assignment.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(a => a.ReminderSentAt, nowUtc), ct);
        }

        var cutoff = nowUtc - ReadRetention;
        var pruned = await _db.Notifications.Where(n => n.IsRead && n.CreatedAt < cutoff).ExecuteDeleteAsync(ct);
        if (pruned > 0)
            _logger.LogInformation("Köhnə oxunmuş bildirişlər silindi: {Count}", pruned);

        return due.Count;
    }

    /// <summary>Tarix Bakı vaxtı ilə: «21.09.2026 23:59».</summary>
    public static string FormatBaku(DateTime utc) =>
        utc.ToAz().ToString("dd.MM.yyyy HH:mm", System.Globalization.CultureInfo.InvariantCulture);
}

/// <summary>Xatırlatmaları dövri işlədir (standart: 15 dəqiqədən bir).</summary>
public sealed class DeadlineReminderService : BackgroundService
{
    private readonly IServiceScopeFactory _scopes;
    private readonly IConfiguration _configuration;
    private readonly ILogger<DeadlineReminderService> _logger;

    public DeadlineReminderService(IServiceScopeFactory scopes, IConfiguration configuration, ILogger<DeadlineReminderService> logger)
    {
        _scopes = scopes;
        _configuration = configuration;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_configuration.GetValue("Notifications:Reminders:Enabled", true))
            return;

        var interval = TimeSpan.FromMinutes(Math.Max(1, _configuration.GetValue("Notifications:Reminders:IntervalMinutes", 15)));
        using var timer = new PeriodicTimer(interval);
        do
        {
            try
            {
                using var scope = _scopes.CreateScope();
                await scope.ServiceProvider.GetRequiredService<DeadlineReminders>().RunAsync(DateTime.UtcNow, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Son tarix xatırlatmaları işləmədi.");
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
