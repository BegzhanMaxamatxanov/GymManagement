using System.Net;
using System.Net.Mail;
using System.Net.Mime;
using System.Text;
using GymManagementApi.Services.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace GymManagementApi.Services.Implementations;

/// <summary>
/// Dispatches real OTP verification codes via Email SMTP (Gmail / custom SMTP).
/// </summary>
public class OtpDeliverySender : IOtpDeliveryService
{
    private readonly IConfiguration _config;
    private readonly ILogger<OtpDeliverySender> _logger;

    public OtpDeliverySender(
        IConfiguration config,
        ILogger<OtpDeliverySender> logger)
    {
        _config = config;
        _logger = logger;
    }

    public async Task<string> SendEmailOtpAsync(
        string recipientEmail,
        string recipientName,
        string subject,
        string plainTextBody,
        string htmlBody,
        CancellationToken cancellationToken = default)
    {
        var host = (_config["EmailSmtp:Host"] ?? "smtp.gmail.com").Trim();
        var port = int.TryParse(_config["EmailSmtp:Port"], out var parsedPort) && parsedPort > 0 ? parsedPort : 587;
        var enableSsl = !bool.TryParse(_config["EmailSmtp:EnableSsl"], out var parsedSsl) || parsedSsl;
        var username = (_config["EmailSmtp:Username"] ?? string.Empty).Trim();
        var password = (_config["EmailSmtp:Password"] ?? string.Empty).Trim();
        var fromEmail = (_config["EmailSmtp:FromEmail"] ?? string.Empty).Trim();
        if (string.IsNullOrEmpty(fromEmail))
        {
            fromEmail = username;
        }
        var fromName = (_config["EmailSmtp:FromName"] ?? "APEX GYM").Trim();

        // Google displays 16-letter App Passwords as 4 spaced groups ("xxxx xxxx xxxx xxxx").
        if (host.Contains("gmail", StringComparison.OrdinalIgnoreCase))
        {
            password = password.Replace(" ", string.Empty, StringComparison.Ordinal);
        }

        var isLoopback = string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase)
            || string.Equals(host, "127.0.0.1", StringComparison.Ordinal)
            || string.Equals(host, "::1", StringComparison.Ordinal);

        if (string.IsNullOrWhiteSpace(host) || string.IsNullOrWhiteSpace(fromEmail))
        {
            throw new InvalidOperationException("Не настроена почта отправителя (EmailSmtp:Host / EmailSmtp:FromEmail).");
        }

        if (!isLoopback && (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password) || password.StartsWith("YOUR_", StringComparison.OrdinalIgnoreCase)))
        {
            throw new InvalidOperationException(
                "Почта Gmail для отправки кодов ещё не подключена: добавьте 16-буквенный пароль приложения в настройку EmailSmtp:Password.");
        }

        using var message = new MailMessage
        {
            From = new MailAddress(fromEmail, fromName, Encoding.UTF8),
            Subject = subject,
            SubjectEncoding = Encoding.UTF8,
            BodyEncoding = Encoding.UTF8,
            Body = plainTextBody,
            IsBodyHtml = false
        };

        var safeName = string.IsNullOrWhiteSpace(recipientName) ? recipientEmail : recipientName.Trim();
        message.To.Add(new MailAddress(recipientEmail, safeName, Encoding.UTF8));

        if (!string.IsNullOrWhiteSpace(htmlBody))
        {
            var htmlView = AlternateView.CreateAlternateViewFromString(htmlBody, Encoding.UTF8, MediaTypeNames.Text.Html);
            message.AlternateViews.Add(htmlView);
        }

        using var client = new SmtpClient(host, port)
        {
            DeliveryMethod = SmtpDeliveryMethod.Network,
            EnableSsl = enableSsl,
            Timeout = 15000,
            UseDefaultCredentials = false
        };

        if (!string.IsNullOrEmpty(username) && !string.IsNullOrEmpty(password))
        {
            client.Credentials = new NetworkCredential(username, password);
        }

        try
        {
            await client.SendMailAsync(message, cancellationToken);
            _logger.LogInformation("📧 [EMAIL OTP SENT -> {Email}] via {Host}:{Port}", recipientEmail, host, port);
            return "Email";
        }
        catch (SmtpException ex)
        {
            _logger.LogError(ex, "SMTP delivery error ({StatusCode}) sending to {Email} via {Host}:{Port}", ex.StatusCode, recipientEmail, host, port);
            if (ex.Message.Contains("Authentication", StringComparison.OrdinalIgnoreCase)
                || ex.Message.Contains("5.7.0", StringComparison.OrdinalIgnoreCase)
                || ex.Message.Contains("5.7.8", StringComparison.OrdinalIgnoreCase)
                || ex.StatusCode == SmtpStatusCode.ClientNotPermitted)
            {
                throw new InvalidOperationException(
                    "Gmail отклонил вход по SMTP. Проверьте логин и 16-буквенный пароль приложения Google в EmailSmtp:Password.");
            }

            throw new InvalidOperationException($"Не удалось отправить письмо с кодом на Email ({ex.StatusCode}). Проверьте настройки SMTP.");
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected SMTP failure sending to {Email}", recipientEmail);
            throw new InvalidOperationException("Не удалось подключиться к почтовому серверу для отправки кода.");
        }
    }
}
