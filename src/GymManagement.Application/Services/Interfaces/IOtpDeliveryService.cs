namespace GymManagementApi.Services.Interfaces;

/// <summary>
/// Dispatches Email OTP verification codes via configured SMTP server.
/// </summary>
public interface IOtpDeliveryService
{
    Task<string> SendEmailOtpAsync(
        string recipientEmail,
        string recipientName,
        string subject,
        string plainTextBody,
        string htmlBody,
        CancellationToken cancellationToken = default);
}
