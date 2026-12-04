using GymManagementApi.Models;
using GymManagementApi.Repositories.Interfaces;
using GymManagementApi.Services;
using GymManagementApi.Services.Interfaces;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;

namespace GymManagementApi.Services.Implementations;

public class OtpService : IOtpService
{
    private readonly IEmailOtpRepository _repository;
    private readonly IClubClock _clock;
    private readonly byte[] _key;

    public OtpService(IEmailOtpRepository repository, IClubClock clock, IConfiguration configuration)
    {
        _repository = repository;
        _clock = clock;
        _key = OtpCryptoHelper.ResolveHmacKey(configuration["Otp:Key"]);
    }

    public async Task<ServiceResult<bool>> CheckThrottleAsync(string email, OtpPurpose purpose)
    {
        var now = _clock.UtcNow;
        var latest = await _repository.GetLatestByEmailAsync(email, purpose);
        if (latest != null)
        {
            // Applies even to burned codes, otherwise exhausting the attempts would reset the cooldown.
            var wait = (int)Math.Ceiling((latest.CreatedAt.AddSeconds(OtpCryptoHelper.OtpResendCooldownSeconds) - now).TotalSeconds);
            if (wait > 0) return Throttled($"Повторная отправка кода возможна через {wait} сек.", wait);
        }

        var recent = await _repository.CountIssuedSinceAsync(email, purpose, now.AddHours(-1));
        return recent >= OtpCryptoHelper.MaxCodesPerHour
            ? Throttled("Слишком много запросов кода. Повторите через час.", 3600)
            : ServiceResult<bool>.Success(true);
    }

    public async Task<IssuedOtp> StageAsync(string email, OtpPurpose purpose, User? user)
    {
        var now = _clock.UtcNow;
        var code = OtpCryptoHelper.GenerateCode();
        var salt = OtpCryptoHelper.GenerateSalt();
        var token = OtpCryptoHelper.GenerateToken();

        await _repository.MarkUnusedAsUsedAsync(email, purpose);
        await _repository.AddAsync(new EmailOtp
        {
            TargetEmail = email,
            Purpose = purpose,
            CodeSalt = salt,
            CodeHash = OtpCryptoHelper.ComputeHash(_key, salt, code),
            ChallengeToken = token,
            TargetUserId = user?.Id,
            TargetRole = user?.Role,
            ExpiresAt = now.AddSeconds(OtpCryptoHelper.OtpExpirySeconds),
            MaxAttempts = OtpCryptoHelper.OtpMaxAttempts,
            CreatedAt = now
        });

        return new IssuedOtp(code, token);
    }

    public async Task<OtpCheck> ConsumeAsync(string challengeToken, OtpPurpose purpose, string code)
    {
        var otp = await _repository.GetByChallengeTokenForUpdateAsync(challengeToken.Trim());
        if (otp == null || otp.Purpose != purpose)
        {
            return new OtpCheck(null, "Сессия подтверждения не найдена. Запросите код заново.", false);
        }

        if (otp.IsUsed || otp.FailedAttempts >= otp.MaxAttempts)
        {
            return new OtpCheck(null, "Этот код уже использован или заблокирован. Запросите новый код.", false);
        }

        if (otp.ExpiresAt <= _clock.UtcNow)
        {
            return new OtpCheck(null, "Срок действия кода истёк. Запросите новый код.", false);
        }

        if (!OtpCryptoHelper.VerifyHash(_key, otp.CodeSalt, code.Trim(), otp.CodeHash))
        {
            otp.FailedAttempts++;
            var left = otp.MaxAttempts - otp.FailedAttempts;
            otp.IsUsed = left <= 0;
            await _repository.SaveChangesAsync();
            return new OtpCheck(null, left <= 0
                ? "Превышено число попыток ввода кода. Запросите новый код."
                : $"Неверный код. Осталось попыток: {left}.", true);
        }

        otp.IsUsed = true;
        return new OtpCheck(otp, null, true);
    }

    public async Task RevokeAsync(string challengeToken)
    {
        var otp = await _repository.GetByChallengeTokenForUpdateAsync(challengeToken);
        if (otp is { IsUsed: false })
        {
            otp.IsUsed = true;
            await _repository.SaveChangesAsync();
        }
    }

    private static ServiceResult<bool> Throttled(string message, int retryAfterSeconds) =>
        ServiceResult<bool>.Failure(message, StatusCodes.Status429TooManyRequests,
            new Dictionary<string, string[]> { ["retryAfterSeconds"] = new[] { retryAfterSeconds.ToString() } });
}
