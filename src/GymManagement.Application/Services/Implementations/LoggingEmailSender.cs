using GymManagementApi.Services.Interfaces;
using Microsoft.Extensions.Logging;

namespace GymManagementApi.Services.Implementations;

/// <summary>
/// Development stand-in used when SMTP is not configured: writes the message to the log.
/// Never register it outside Development, because messages contain one-time codes.
/// </summary>
public class LoggingEmailSender : IEmailSender
{
    private readonly ILogger<LoggingEmailSender> _logger;

    public LoggingEmailSender(ILogger<LoggingEmailSender> logger) => _logger = logger;

    public Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
    {
        _logger.LogWarning("DEV MAIL to {To}: {Subject}\n{Body}", message.To, message.Subject, message.PlainText);
        return Task.CompletedTask;
    }
}
