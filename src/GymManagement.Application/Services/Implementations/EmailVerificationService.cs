using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using GymManagementApi.Services.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace GymManagementApi.Services.Implementations;

/// <summary>
/// Multi-layer email deliverability verifier:
/// 1) Syntax, Gmail local-part rules, disposable & fake domain rejection, typo hints
/// 2) Live RFC-1035 DNS MX record lookup (8.8.8.8 / 1.1.1.1)
/// 3) Direct SMTP MX RCPT TO check (catches non-existent @gmail.com and 550 5.1.1 addresses before DB save/send).
/// </summary>
public class EmailVerificationService : IEmailVerificationService
{
    private static readonly Regex BasicLocalRegex = new(@"^[a-z0-9._+-]+$", RegexOptions.Compiled);
    private static readonly Regex GmailBaseLocalRegex = new(@"^[a-z0-9.]+$", RegexOptions.Compiled);
    private static readonly Regex DomainRegex = new(@"^(?:[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?\.)+[a-z]{2,24}$", RegexOptions.Compiled);

    private static readonly Dictionary<string, string> TypoDomainSuggestions = new(StringComparer.OrdinalIgnoreCase)
    {
        ["gmial.com"] = "gmail.com",
        ["gmal.com"] = "gmail.com",
        ["gamil.com"] = "gmail.com",
        ["gnail.com"] = "gmail.com",
        ["gmaill.com"] = "gmail.com",
        ["gmail.con"] = "gmail.com",
        ["gmail.cm"] = "gmail.com",
        ["gmail.co"] = "gmail.com",
        ["gmail.om"] = "gmail.com",
        ["gmail.ru"] = "gmail.com",
        ["yandx.ru"] = "yandex.ru",
        ["yadex.ru"] = "yandex.ru",
        ["yndex.ru"] = "yandex.ru",
        ["yandex.ri"] = "yandex.ru",
        ["mail.ri"] = "mail.ru",
        ["mal.ru"] = "mail.ru",
        ["maik.ru"] = "mail.ru",
        ["bk.ri"] = "bk.ru",
        ["list.ri"] = "list.ru",
        ["inbox.ri"] = "inbox.ru",
        ["outlok.com"] = "outlook.com",
        ["outllok.com"] = "outlook.com",
        ["hotmal.com"] = "hotmail.com",
        ["hotmai.com"] = "hotmail.com",
        ["iclod.com"] = "icloud.com",
        ["icoud.com"] = "icloud.com",
        ["yaho.com"] = "yahoo.com",
        ["yhoo.com"] = "yahoo.com"
    };

    private static readonly HashSet<string> BlockedFakeAndDisposableDomains = new(StringComparer.OrdinalIgnoreCase)
    {
        "example.com", "example.org", "example.net", "example.edu",
        "test.com", "test.ru", "test.org", "test.net",
        "fake.com", "fake.ru", "fakeinbox.com", "none.com", "noemail.com",
        "invalid.com", "localhost", "localhost.localdomain", "domain.com",
        "email.com", "asdf.com", "qwerty.com",
        "mailinator.com", "mailinator.net", "guerrillamail.com", "guerrillamail.org",
        "guerrillamailblock.com", "sharklasers.com", "10minutemail.com", "10minutemail.net",
        "tempmail.com", "temp-mail.org", "temp-mail.ru", "tmpmail.org", "tmpmail.net",
        "yopmail.com", "yopmail.fr", "yopmail.net", "trashmail.com", "trashmail.net",
        "getnada.com", "nada.email", "dispostable.com", "throwawaymail.com",
        "mohmal.com", "maildrop.cc", "burnermail.io", "emailondeck.com",
        "mintemail.com", "mytemp.email", "mailnesia.com", "dropmail.me"
    };

    private static readonly string[] BlockedTlds = { ".local", ".localhost", ".invalid", ".test", ".example", ".internal", ".lan", ".home" };

    private static readonly string[] MailboxMissingMarkers =
    {
        "does not exist",
        "no such user",
        "user unknown",
        "unknown user",
        "recipient address rejected",
        "invalid recipient",
        "no mailbox",
        "mailbox unavailable",
        "mailbox not found",
        "address not found",
        "user not found",
        "nosuchuser",
        "5.1.1",
        "account has been disabled",
        "doesn't have a"
    };

    private static readonly string[] ServerPolicyMarkers =
    {
        "blacklist",
        "spamhaus",
        "blocked using",
        "client host",
        "reverse dns",
        "ptr",
        "rate limit",
        "too many connections",
        "greylist",
        "relay access denied"
    };

    private readonly IConfiguration _config;
    private readonly ILogger<EmailVerificationService> _logger;

    public EmailVerificationService(
        IConfiguration config,
        ILogger<EmailVerificationService> logger)
    {
        _config = config;
        _logger = logger;
    }

    public async Task<EmailVerificationResult> VerifyDeliverableAsync(string normalizedEmail, CancellationToken cancellationToken = default)
    {
        var email = (normalizedEmail ?? string.Empty).Trim().ToLowerInvariant();
        var atIdx = email.IndexOf('@');
        if (atIdx <= 0 || atIdx != email.LastIndexOf('@') || atIdx >= email.Length - 1)
        {
            return new EmailVerificationResult(false, "Укажите корректный Email адрес.");
        }

        var local = email[..atIdx];
        var domainRaw = email[(atIdx + 1)..];
        string domain;
        try
        {
            domain = new IdnMapping().GetAscii(domainRaw).ToLowerInvariant();
        }
        catch
        {
            return new EmailVerificationResult(false, "Некорректный домен Email адреса.");
        }

        if (local.Length > 64 || !BasicLocalRegex.IsMatch(local) || local.StartsWith('.') || local.EndsWith('.') || local.Contains(".."))
        {
            return new EmailVerificationResult(false, "Укажите корректный Email адрес.");
        }

        if (BlockedTlds.Any(tld => domain.EndsWith(tld, StringComparison.OrdinalIgnoreCase)) || !DomainRegex.IsMatch(domain))
        {
            return new EmailVerificationResult(false, "Укажите реальный существующий Email адрес.");
        }

        if (TypoDomainSuggestions.TryGetValue(domain, out var suggested))
        {
            return new EmailVerificationResult(
                false,
                $"Похоже на опечатку в домене «{domain}». Возможно, вы имели в виду «{local}@{suggested}»?");
        }

        if (BlockedFakeAndDisposableDomains.Contains(domain))
        {
            return new EmailVerificationResult(
                false,
                "Временные и тестовые Email не принимаются. Укажите ваш настоящий почтовый ящик.");
        }

        // Enforce Google's actual Gmail username policy before hitting external servers.
        if (domain is "gmail.com" or "googlemail.com")
        {
            var plusIdx = local.IndexOf('+');
            var baseLocal = plusIdx >= 0 ? local[..plusIdx] : local;
            if (!GmailBaseLocalRegex.IsMatch(baseLocal) || baseLocal.Length < 6 || baseLocal.Length > 30)
            {
                return new EmailVerificationResult(
                    false,
                    "Некорректный Gmail-адрес (имя до @ должно быть от 6 до 30 латинских символов/цифр). Укажите существующий Email.");
            }
        }

        // 2. Live DNS MX lookup
        var (dnsStatus, mxHosts) = await ResolveMxHostsAsync(domain, cancellationToken);
        if (dnsStatus == DnsLookupOutcome.NoSuchDomainOrNoMailServer)
        {
            return new EmailVerificationResult(
                false,
                $"Почтовый домен «{domain}» не существует или не принимает письма. Введите реальный Email.");
        }

        if (dnsStatus == DnsLookupOutcome.Success && mxHosts.Count > 0)
        {
            // 3. Direct SMTP MX RCPT TO check (catches non-existent @gmail.com / strict MX servers)
            var smtpCheck = await ProbeSmtpMailboxAsync(mxHosts[0], email, cancellationToken);
            if (!smtpCheck.IsValid)
            {
                return smtpCheck;
            }
        }

        return new EmailVerificationResult(true);
    }

    private enum DnsLookupOutcome
    {
        Success,
        NoSuchDomainOrNoMailServer,
        NetworkUnavailable
    }

    private async Task<(DnsLookupOutcome Outcome, List<string> MxHosts)> ResolveMxHostsAsync(string asciiDomain, CancellationToken ct)
    {
        foreach (var dnsServer in new[] { "8.8.8.8", "1.1.1.1" })
        {
            try
            {
                var (status, hosts) = await QueryMxViaUdpAsync(dnsServer, asciiDomain, ct);
                if (status != DnsLookupOutcome.NetworkUnavailable)
                {
                    return (status, hosts);
                }
            }
            catch (Exception ex) when (ex is SocketException or OperationCanceledException)
            {
                _logger.LogDebug(ex, "DNS MX UDP lookup via {DnsServer} failed for {Domain}", dnsServer, asciiDomain);
            }
        }

        // Fallback to OS DNS A/AAAA resolution if UDP port 53 is restricted
        try
        {
            using var fallbackCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            fallbackCts.CancelAfter(TimeSpan.FromSeconds(2));
            var entry = await Dns.GetHostEntryAsync(asciiDomain, fallbackCts.Token);
            return entry.AddressList.Length > 0
                ? (DnsLookupOutcome.Success, new List<string>())
                : (DnsLookupOutcome.NoSuchDomainOrNoMailServer, new List<string>());
        }
        catch (SocketException ex) when (ex.SocketErrorCode == SocketError.HostNotFound || ex.SocketErrorCode == SocketError.NoData)
        {
            return (DnsLookupOutcome.NoSuchDomainOrNoMailServer, new List<string>());
        }
        catch
        {
            return (DnsLookupOutcome.NetworkUnavailable, new List<string>());
        }
    }

    private static async Task<(DnsLookupOutcome Outcome, List<string> MxHosts)> QueryMxViaUdpAsync(string dnsIp, string domain, CancellationToken ct)
    {
        var query = BuildDnsMxQuery(domain, out var txId);
        using var udp = new UdpClient();
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeoutCts.CancelAfter(TimeSpan.FromMilliseconds(2500));

        await udp.SendAsync(query, query.Length, dnsIp, 53);
        var recv = await udp.ReceiveAsync(timeoutCts.Token);
        var data = recv.Buffer;

        if (data.Length < 12) return (DnsLookupOutcome.NetworkUnavailable, new List<string>());
        var respId = (ushort)((data[0] << 8) | data[1]);
        if (respId != txId) return (DnsLookupOutcome.NetworkUnavailable, new List<string>());

        var rcode = data[3] & 0x0F;
        if (rcode == 3) // NXDOMAIN
        {
            return (DnsLookupOutcome.NoSuchDomainOrNoMailServer, new List<string>());
        }
        if (rcode != 0)
        {
            return (DnsLookupOutcome.NetworkUnavailable, new List<string>());
        }

        var qdCount = (data[4] << 8) | data[5];
        var anCount = (data[6] << 8) | data[7];
        var offset = 12;

        for (var i = 0; i < qdCount; i++)
        {
            SkipDnsName(data, ref offset);
            offset += 4; // QTYPE + QCLASS
            if (offset > data.Length) return (DnsLookupOutcome.NetworkUnavailable, new List<string>());
        }

        var records = new List<(int Pref, string Host)>();
        var sawNullMx = false;

        for (var i = 0; i < anCount && offset + 10 <= data.Length; i++)
        {
            SkipDnsName(data, ref offset);
            if (offset + 10 > data.Length) break;

            var type = (data[offset] << 8) | data[offset + 1];
            var rdLen = (data[offset + 8] << 8) | data[offset + 9];
            var rdataStart = offset + 10;
            offset = rdataStart + rdLen;
            if (offset > data.Length) break;

            if (type == 15 && rdLen >= 3) // MX
            {
                var pref = (data[rdataStart] << 8) | data[rdataStart + 1];
                var target = ReadDnsName(data, rdataStart + 2).TrimEnd('.');
                if (string.IsNullOrEmpty(target))
                {
                    sawNullMx = true;
                }
                else
                {
                    records.Add((pref, target));
                }
            }
        }

        if (records.Count == 0 || (sawNullMx && records.Count == 0))
        {
            return (DnsLookupOutcome.NoSuchDomainOrNoMailServer, new List<string>());
        }

        var ordered = records
            .OrderBy(r => r.Pref)
            .Select(r => r.Host)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        return (DnsLookupOutcome.Success, ordered);
    }

    private async Task<EmailVerificationResult> ProbeSmtpMailboxAsync(string mxHost, string targetEmail, CancellationToken ct)
    {
        var senderEmail = (_config["EmailSmtp:FromEmail"] ?? _config["EmailSmtp:Username"] ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(senderEmail) || !senderEmail.Contains('@'))
        {
            senderEmail = "noreply@gmail.com";
        }

        try
        {
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeoutCts.CancelAfter(TimeSpan.FromMilliseconds(6000));

            using var tcp = new TcpClient();
            await tcp.ConnectAsync(mxHost, 25, timeoutCts.Token);
            await using var stream = tcp.GetStream();
            using var reader = new StreamReader(stream, Encoding.ASCII);
            await using var writer = new StreamWriter(stream, Encoding.ASCII) { AutoFlush = true, NewLine = "\r\n" };

            var (greetCode, _) = await ReadSmtpResponseAsync(reader, timeoutCts.Token);
            if (greetCode != 220)
            {
                return new EmailVerificationResult(true);
            }

            await writer.WriteLineAsync("EHLO apexgym.local");
            var (ehloCode, _) = await ReadSmtpResponseAsync(reader, timeoutCts.Token);
            if (ehloCode >= 400)
            {
                return new EmailVerificationResult(true);
            }

            await writer.WriteLineAsync($"MAIL FROM:<{senderEmail}>");
            var (mailCode, _) = await ReadSmtpResponseAsync(reader, timeoutCts.Token);
            if (mailCode >= 400)
            {
                return new EmailVerificationResult(true);
            }

            await writer.WriteLineAsync($"RCPT TO:<{targetEmail}>");
            var (rcptCode, rcptMsg) = await ReadSmtpResponseAsync(reader, timeoutCts.Token);

            try { await writer.WriteLineAsync("QUIT"); } catch { }

            if (rcptCode >= 500)
            {
                var lower = rcptMsg.ToLowerInvariant();
                var isPolicyBlock = ServerPolicyMarkers.Any(lower.Contains);
                var isMailboxInvalid = MailboxMissingMarkers.Any(lower.Contains) || rcptCode is 550 or 551 or 553;

                if (isMailboxInvalid && !isPolicyBlock)
                {
                    _logger.LogInformation("SMTP MX {MxHost} rejected {Email} ({Code}): {Msg}", mxHost, targetEmail, rcptCode, rcptMsg);
                    return new EmailVerificationResult(
                        false,
                        $"Почтовый ящик «{targetEmail}» не существует. Проверьте написание и введите реальный существующий Email.");
                }
            }

            return new EmailVerificationResult(true);
        }
        catch (Exception ex) when (ex is SocketException or IOException or OperationCanceledException)
        {
            // Some MX providers drop or greylist direct port-25 probes; the 6-digit OTP email still protects verification.
            _logger.LogDebug(ex, "SMTP probe inconclusive for {Email} via {MxHost}:25; proceeding to OTP email dispatch.", targetEmail, mxHost);
            return new EmailVerificationResult(true);
        }
    }

    private static async Task<(int Code, string Message)> ReadSmtpResponseAsync(StreamReader reader, CancellationToken ct)
    {
        var sb = new StringBuilder();
        int code = 0;

        while (true)
        {
            var line = await reader.ReadLineAsync(ct);
            if (line == null) break;
            sb.AppendLine(line);
            if (line.Length >= 3 && int.TryParse(line.AsSpan(0, 3), out var parsed))
            {
                code = parsed;
            }
            if (line.Length < 4 || line[3] == ' ')
            {
                break;
            }
        }

        return (code, sb.ToString());
    }

    private static byte[] BuildDnsMxQuery(string domain, out ushort txId)
    {
        txId = (ushort)Random.Shared.Next(1, 65535);
        using var ms = new MemoryStream(64);
        ms.WriteByte((byte)(txId >> 8));
        ms.WriteByte((byte)(txId & 0xFF));
        ms.Write(new byte[] { 0x01, 0x00, 0x00, 0x01, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00 });
        foreach (var label in domain.Split('.', StringSplitOptions.RemoveEmptyEntries))
        {
            var bytes = Encoding.ASCII.GetBytes(label);
            ms.WriteByte((byte)bytes.Length);
            ms.Write(bytes);
        }
        ms.WriteByte(0x00);
        ms.Write(new byte[] { 0x00, 0x0F, 0x00, 0x01 }); // QTYPE=MX (15), QCLASS=IN (1)
        return ms.ToArray();
    }

    private static void SkipDnsName(byte[] packet, ref int offset)
    {
        var jumps = 0;
        while (offset < packet.Length && jumps++ < 32)
        {
            var len = packet[offset];
            if (len == 0)
            {
                offset += 1;
                return;
            }
            if ((len & 0xC0) == 0xC0)
            {
                offset += 2;
                return;
            }
            offset += 1 + len;
        }
    }

    private static string ReadDnsName(byte[] packet, int offset)
    {
        var sb = new StringBuilder();
        var visited = 0;
        while (offset < packet.Length && visited++ < 32)
        {
            var len = packet[offset];
            if (len == 0) break;
            if ((len & 0xC0) == 0xC0)
            {
                if (offset + 1 >= packet.Length) break;
                offset = ((len & 0x3F) << 8) | packet[offset + 1];
                continue;
            }
            offset += 1;
            if (offset + len > packet.Length) break;
            if (sb.Length > 0) sb.Append('.');
            sb.Append(Encoding.ASCII.GetString(packet, offset, len));
            offset += len;
        }
        return sb.ToString();
    }
}
