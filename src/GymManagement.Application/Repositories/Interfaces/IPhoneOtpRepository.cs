using GymManagementApi.Models;

namespace GymManagementApi.Repositories.Interfaces;

public interface IPhoneOtpRepository
{
    Task<PhoneOtp?> GetByChallengeTokenAsync(string challengeToken);
    Task<PhoneOtp?> GetByChallengeTokenForUpdateAsync(string challengeToken);
    Task<PhoneOtp?> GetLatestByEmailAsync(string normalizedEmail, OtpPurpose purpose);
    Task MarkPreviousUnusedByEmailAsUsedAsync(string normalizedEmail, OtpPurpose purpose);
    Task AddAsync(PhoneOtp otp);
    Task SaveChangesAsync();
}
