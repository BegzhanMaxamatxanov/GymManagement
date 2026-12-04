using System.Globalization;
using System.Text.RegularExpressions;
using GymManagementApi.Services.Interfaces;
using DnsClient;
using Microsoft.Extensions.Logging;

namespace GymManagementApi.Services.Implementations;

/// <summary>
/// Rejects obviously undeliverable addresses: bad syntax, common typos, disposable domains and
/// domains without mail servers. Ownership itself is proven by the e-mailed code.
/// </summary>
public class EmailVerificationService : IEmailVerificationService
{
    private static readonly Regex LocalRegex = new(@"^[a-z0-9._+-]+$", RegexOptions.Compiled);
    private static readonly Regex DomainRegex = new(@"^(?:[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?\.)+[a-z]{2,24}$", RegexOptions.Compiled);
    private static readonly string[] BlockedTlds = { ".local", ".localhost", ".invalid", ".test", ".example", ".internal", ".lan", ".home" };

    private static readonly Dictionary<string, string> Typos = new(StringComparer.OrdinalIgnoreCase)
    {
        ["gmial.com"] = "gmail.com", ["gmal.com"] = "gmail.com", ["gamil.com"] = "gmail.com",
        ["gnail.com"] = "gmail.com", ["gmaill.com"] = "gmail.com", ["gmail.con"] = "gmail.com",
        ["gmail.cm"] = "gmail.com", ["gmail.co"] = "gmail.com", ["gmail.om"] = "gmail.com",
        ["yandx.ru"] = "yandex.ru", ["yadex.ru"] = "yandex.ru", ["mail.ri"] = "mail.ru",
        ["maik.ru"] = "mail.ru", ["outlok.com"] = "outlook.com", ["hotmal.com"] = "hotmail.com",
        ["iclod.com"] = "icloud.com", ["yaho.com"] = "yahoo.com"
    };

    private static readonly HashSet<string> BlockedDomains = new(StringComparer.OrdinalIgnoreCase)
    {
        "example.com", "example.org", "example.net", "test.com", "fake.com", "mailinator.com",
        "guerrillamail.com", "sharklasers.com", "10minutemail.com", "tempmail.com", "temp-mail.org",
        "yopmail.com", "trashmail.com", "getnada.com", "dispostable.com", "throwawaymail.com",
        "maildrop.cc", "burnermail.io", "emailondeck.com", "mytemp.email", "dropmail.me"
    };

    private readonly ILookupClient _dns;
    private readonly ILogger<EmailVerificationService> _logger;

    public EmailVerificationService(ILookupClient dns, ILogger<EmailVerificationService> logger)
    {
        _dns = dns;
        _logger = logger;
    }

    public async Task<EmailVerificationResult> VerifyDeliverableAsync(string normalizedEmail, CancellationToken cancellationToken = default)
    {
        var email = (normalizedEmail ?? string.Empty).Trim().ToLowerInvariant();
        var at = email.IndexOf('@');
        if (at <= 0 || at != email.LastIndexOf('@') || at == email.Length - 1)
        {
            return Invalid("Укажите корректный Email адрес.");
        }

        var local = email[..at];
        string domain;
        try
        {
            domain = new IdnMapping().GetAscii(email[(at + 1)..]).ToLowerInvariant();
        }
        catch (ArgumentException)
        {
            return Invalid("Некорректный домен Email адреса.");
        }

        if (local.Length > 64 || !LocalRegex.IsMatch(local) || local.StartsWith('.') || local.EndsWith('.') || local.Contains(".."))
        {
            return Invalid("Укажите корректный Email адрес.");
        }

        if (!DomainRegex.IsMatch(domain) || BlockedTlds.Any(domain.EndsWith))
        {
            return Invalid("Укажите реальный существующий Email адрес.");
        }

        if (Typos.TryGetValue(domain, out var suggestion))
        {
            return Invalid($"Похоже на опечатку в домене «{domain}». Возможно, вы имели в виду «{local}@{suggestion}»?");
        }

        if (BlockedDomains.Contains(domain))
        {
            return Invalid("Временные и тестовые Email не принимаются.");
        }

        return await HasMailServerAsync(domain, cancellationToken)
            ? new EmailVerificationResult(true)
            : Invalid($"Почтовый домен «{domain}» не существует или не принимает письма.");
    }

    /// <summary>Fails open: a DNS outage must not block registration.</summary>
    private async Task<bool> HasMailServerAsync(string domain, CancellationToken ct)
    {
        try
        {
            var response = await _dns.QueryAsync(domain, QueryType.MX, cancellationToken: ct);
            if (response.Header.ResponseCode == DnsHeaderResponseCode.NotExistentDomain) return false;
            if (response.HasError) return true;
            return response.Answers.MxRecords().Any(mx => mx.Exchange.Value != ".");
        }
        catch (DnsResponseException ex)
        {
            _logger.LogWarning(ex, "MX lookup for {Domain} was inconclusive", domain);
            return true;
        }
    }

    private static EmailVerificationResult Invalid(string message) => new(false, message);
}
