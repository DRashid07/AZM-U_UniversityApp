namespace Azmiu.Api.Email;

/// <summary>
/// SMTP qoşulmayanda (yalnız development) məktub API konsoluna yazılır — təsdiq linkini oradan götürmək olar.
/// </summary>
public class LoggingEmailSender : IEmailSender
{
    private readonly ILogger<LoggingEmailSender> _logger;

    public LoggingEmailSender(ILogger<LoggingEmailSender> logger) => _logger = logger;

    public Task SendAsync(string toEmail, string subject, string htmlBody, CancellationToken ct = default)
    {
        _logger.LogInformation("EMAIL (dev) -> {To} | {Subject}\n{Body}", toEmail, subject, htmlBody);
        return Task.CompletedTask;
    }
}
