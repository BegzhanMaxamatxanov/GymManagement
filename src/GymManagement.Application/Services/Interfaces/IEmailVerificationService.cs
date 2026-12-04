namespace GymManagementApi.Services.Interfaces;

public record EmailVerificationResult(bool IsValid, string? ErrorMessage = null);

/// <summary>
/// Validates that a registration Email belongs to a real existing mail domain (DNS MX),
/// is not disposable/typoed, and is not rejected as non-existent by the recipient mail server.
/// </summary>
public interface IEmailVerificationService
{
    Task<EmailVerificationResult> VerifyDeliverableAsync(string normalizedEmail, CancellationToken cancellationToken = default);
}
