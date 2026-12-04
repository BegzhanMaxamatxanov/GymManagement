using System.Net;
using System.Net.Mail;
using System.Net.Mime;
using System.Text;
using GymManagementApi.Services.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace GymManagementApi.Services.Implementations;

/// <summary>Sends e-mail through the SMTP server from the <c>EmailSmtp</c> configuration section.</summary>
public class SmtpEmailSender : IEmailSender
{
    private readonly IConfiguration _config;
    private readonly ILogger<SmtpEmailSender> _logger;

    public SmtpEmailSender(IConfiguration config, ILogger<SmtpEmailSender> logger)
    {
        _config = config;
        _logger = logger;
    }

    /// <summary>True when enough settings are present to attempt delivery.</summary>
    public static bool IsConfigured(IConfiguration config)
    {
        var host = config["EmailSmtp:Host"]?.Trim();
        if (string.IsNullOrEmpty(host)) return false;
        if (IsLoopback(host)) return !string.IsNullOrWhiteSpace(config["EmailSmtp:FromEmail"]);
        return !string.IsNullOrWhiteSpace(config["EmailSmtp:Username"])
            && !string.IsNullOrWhiteSpace(config["EmailSmtp:Password"]);
    }

    public async Task SendAsync(EmailMessage email, CancellationToken cancellationToken = default)
    {
        if (!IsConfigured(_config))
        {
            _logger.LogError("SMTP is not configured: set EmailSmtp:Host, Username and Password.");
            throw new InvalidOperationException("Отправка писем временно недоступна. Обратитесь к администратору клуба.");
        }

        var host = _config["EmailSmtp:Host"]!.Trim();
        var port = int.TryParse(_config["EmailSmtp:Port"], out var parsedPort) && parsedPort > 0 ? parsedPort : 587;
        var enableSsl = !bool.TryParse(_config["EmailSmtp:EnableSsl"], out var parsedSsl) || parsedSsl;
        var username = _config["EmailSmtp:Username"]?.Trim() ?? string.Empty;
        var password = _config["EmailSmtp:Password"]?.Trim() ?? string.Empty;
        var fromEmail = _config["EmailSmtp:FromEmail"]?.Trim();
        var fromName = _config["EmailSmtp:FromName"]?.Trim() ?? "APEX GYM";

        // Google shows 16-letter app passwords as four spaced groups.
        if (host.Contains("gmail", StringComparison.OrdinalIgnoreCase))
        {
            password = password.Replace(" ", string.Empty, StringComparison.Ordinal);
        }

        using var message = new MailMessage
        {
            From = new MailAddress(string.IsNullOrEmpty(fromEmail) ? username : fromEmail, fromName, Encoding.UTF8),
            Subject = email.Subject,
            SubjectEncoding = Encoding.UTF8,
            BodyEncoding = Encoding.UTF8,
            Body = email.PlainText,
            IsBodyHtml = false
        };
        var safeName = string.IsNullOrWhiteSpace(email.RecipientName) ? email.To : email.RecipientName.Trim();
        message.To.Add(new MailAddress(email.To, safeName, Encoding.UTF8));
        message.AlternateViews.Add(AlternateView.CreateAlternateViewFromString(email.HtmlBody, Encoding.UTF8, MediaTypeNames.Text.Html));

        using var client = new SmtpClient(host, port)
        {
            DeliveryMethod = SmtpDeliveryMethod.Network,
            EnableSsl = enableSsl,
            Timeout = 15000,
            UseDefaultCredentials = false
        };
        if (username.Length > 0 && password.Length > 0)
        {
            client.Credentials = new NetworkCredential(username, password);
        }

        try
        {
            await client.SendMailAsync(message, cancellationToken);
        }
        catch (SmtpException ex)
        {
            _logger.LogError(ex, "SMTP delivery failed ({StatusCode}) via {Host}:{Port}", ex.StatusCode, host, port);
            throw new InvalidOperationException("Не удалось отправить письмо. Попробуйте позже.", ex);
        }
    }

    private static bool IsLoopback(string host) =>
        host.Equals("localhost", StringComparison.OrdinalIgnoreCase) || host is "127.0.0.1" or "::1";
}
