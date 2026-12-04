using GymManagementApi.Models;

namespace GymManagementApi.Services.Interfaces;

/// <summary>A freshly created code that still has to be delivered.</summary>
public sealed record IssuedOtp(string Code, string ChallengeToken);

/// <summary>Result of checking a code. <see cref="Mutated"/> means the transaction must be committed.</summary>
public sealed record OtpCheck(EmailOtp? Otp, string? Error, bool Mutated);

public interface IOtpService
{
    /// <summary>Refuses a new code while the cooldown or the hourly limit applies.</summary>
    Task<ServiceResult<bool>> CheckThrottleAsync(string email, OtpPurpose purpose);

    /// <summary>Invalidates earlier codes and stages a new one. The caller saves changes.</summary>
    Task<IssuedOtp> StageAsync(string email, OtpPurpose purpose, User? user);

    /// <summary>
    /// Validates a code inside the caller's transaction and counts failed attempts.
    /// On success the code is consumed.
    /// </summary>
    Task<OtpCheck> ConsumeAsync(string challengeToken, OtpPurpose purpose, string code);

    /// <summary>Burns a code that could not be delivered.</summary>
    Task RevokeAsync(string challengeToken);
}
