namespace GymManagementApi.Services.Interfaces;

/// <summary>An outgoing e-mail.</summary>
public sealed record EmailMessage(string To, string RecipientName, string Subject, string PlainText, string HtmlBody);

public interface IEmailSender
{
    /// <summary>Delivers a message.</summary>
    /// <exception cref="InvalidOperationException">Delivery failed; the message is safe to show to the user.</exception>
    Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default);
}
