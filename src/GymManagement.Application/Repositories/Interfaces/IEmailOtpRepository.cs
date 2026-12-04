using GymManagementApi.Models;

namespace GymManagementApi.Repositories.Interfaces;

public interface IEmailOtpRepository
{
    Task<EmailOtp?> GetByChallengeTokenAsync(string challengeToken);
    Task<EmailOtp?> GetByChallengeTokenForUpdateAsync(string challengeToken);
    Task<EmailOtp?> GetLatestByEmailAsync(string normalizedEmail, OtpPurpose purpose);
    Task<int> CountIssuedSinceAsync(string normalizedEmail, OtpPurpose purpose, DateTime sinceUtc);
    Task MarkUnusedAsUsedAsync(string normalizedEmail, OtpPurpose purpose);
    Task AddAsync(EmailOtp otp);
    Task SaveChangesAsync();
}
