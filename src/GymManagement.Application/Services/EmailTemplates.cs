using System.Net;
using GymManagementApi.Services.Interfaces;

namespace GymManagementApi.Services;

/// <summary>Builds the club's e-mails. All interpolated values are HTML encoded.</summary>
public static class EmailTemplates
{
    /// <summary>A one-time code message. The code is deliberately kept out of the subject line.</summary>
    public static EmailMessage Code(string to, string name, string title, string intro, string code) =>
        Build(to, name, $"APEX GYM: {title}", $"{intro}\n\nКод: {code}\nДействует 5 минут. Никому его не сообщайте.",
            $"<p>{WebUtility.HtmlEncode(intro)}</p><p style=\"font:800 32px monospace;letter-spacing:8px\">{WebUtility.HtmlEncode(code)}</p><p>Действует 5 минут. Никому его не сообщайте.</p>");

    /// <summary>A plain informational message.</summary>
    public static EmailMessage Notice(string to, string name, string title, string text) =>
        Build(to, name, $"APEX GYM: {title}", text, $"<p>{WebUtility.HtmlEncode(text)}</p>");

    private static EmailMessage Build(string to, string name, string subject, string text, string html)
    {
        var greeting = string.IsNullOrWhiteSpace(name) ? "Здравствуйте!" : $"Здравствуйте, {name.Trim()}!";
        return new EmailMessage(to, name, subject, $"{greeting}\n\n{text}",
            $"<div style=\"font-family:sans-serif;max-width:480px\"><p>{WebUtility.HtmlEncode(greeting)}</p>{html}</div>");
    }
}
