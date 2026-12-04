using FluentValidation;
using GymManagementApi.DTOs;
using GymManagementApi.Models;
using GymManagementApi.Repositories.Interfaces;
using GymManagementApi.Services;
using GymManagementApi.Services.Interfaces;
using Microsoft.AspNetCore.Http;

namespace GymManagementApi.Services.Implementations;

public class AuthService : IAuthService
{
    private const int MaxFailedLogins = 5;
    private static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan LoginSessionLifetime = TimeSpan.FromMinutes(15);
    private const string BadCredentials = "Неверный email или пароль.";

    /// <summary>Verified against when the account does not exist, so response time does not reveal it.</summary>
    private static readonly string DummyHash = BCrypt.Net.BCrypt.HashPassword("timing-equalizer");

    private readonly IUserRepository _users;
    private readonly ITrainerRepository _trainers;
    private readonly IEmailOtpRepository _otpRepository;
    private readonly IOtpService _otp;
    private readonly IEmailSender _email;
    private readonly IEmailVerificationService _emailVerifier;
    private readonly IJwtService _jwt;
    private readonly IAccountCleanupService _cleanup;
    private readonly IAuditService _audit;
    private readonly IClubClock _clock;
    private readonly IValidator<LoginDto> _loginValidator;
    private readonly IValidator<VerifyLoginOtpDto> _verifyValidator;
    private readonly IValidator<ResetPasswordDto> _resetValidator;
    private readonly IValidator<UpdateProfileDto> _profileValidator;

    public AuthService(
        IUserRepository users, ITrainerRepository trainers, IEmailOtpRepository otpRepository, IOtpService otp,
        IEmailSender email, IEmailVerificationService emailVerifier, IJwtService jwt, IAccountCleanupService cleanup,
        IAuditService audit, IClubClock clock, IValidator<LoginDto> loginValidator,
        IValidator<VerifyLoginOtpDto> verifyValidator, IValidator<ResetPasswordDto> resetValidator,
        IValidator<UpdateProfileDto> profileValidator)
    {
        _users = users;
        _trainers = trainers;
        _otpRepository = otpRepository;
        _otp = otp;
        _email = email;
        _emailVerifier = emailVerifier;
        _jwt = jwt;
        _cleanup = cleanup;
        _audit = audit;
        _clock = clock;
        _loginValidator = loginValidator;
        _verifyValidator = verifyValidator;
        _resetValidator = resetValidator;
        _profileValidator = profileValidator;
    }

    public async Task<ServiceResult<OtpChallengeResponseDto>> LoginAsync(LoginDto dto)
    {
        if (await _loginValidator.CheckAsync<LoginDto, OtpChallengeResponseDto>(dto) is { } invalid) return invalid;

        var email = dto.Email.Trim().ToLowerInvariant();
        var checkedPassword = await _users.ExecuteInTransactionAsync(async () =>
        {
            var user = await _users.GetByEmailForUpdateAsync(email);
            if (user == null || !user.IsRegistrationCompleted || user.DeletedAt != null)
            {
                BCrypt.Net.BCrypt.Verify(dto.Password, DummyHash);
                return ServiceResult<User>.Failure(BadCredentials, StatusCodes.Status401Unauthorized);
            }

            var now = _clock.UtcNow;
            if (user.LockoutEndsAt > now)
            {
                return ServiceResult<User>.Failure(
                    "Слишком много неудачных попыток. Повторите позже или восстановите пароль.", StatusCodes.Status429TooManyRequests);
            }

            if (!BCrypt.Net.BCrypt.Verify(dto.Password, user.PasswordHash))
            {
                user.FailedLoginCount++;
                if (user.FailedLoginCount >= MaxFailedLogins)
                {
                    user.LockoutEndsAt = now.Add(LockoutDuration);
                    user.FailedLoginCount = 0;
                }
                await _users.SaveChangesAsync();
                return ServiceResult<User>.Failure(BadCredentials, StatusCodes.Status401Unauthorized);
            }

            user.FailedLoginCount = 0;
            user.LockoutEndsAt = null;
            await _users.SaveChangesAsync();
            return ServiceResult<User>.Success(user);
        }, r => r.IsSuccess || r.StatusCode == StatusCodes.Status401Unauthorized);

        if (!checkedPassword.IsSuccess) return checkedPassword.As<OtpChallengeResponseDto>();
        var account = checkedPassword.Data!;

        if (account.IsBlocked)
        {
            return ServiceResult<OtpChallengeResponseDto>.Forbidden("Аккаунт заблокирован. Обратитесь к администратору клуба.");
        }

        if (dto.ExpectedRole is { } expected && account.Role != expected)
        {
            var errors = new Dictionary<string, string[]> { ["actualRole"] = new[] { account.Role.ToString() } };
            var message = expected == UserRole.Trainer && account.TrainerApprovalStatus == TrainerApprovalStatus.Pending
                ? "Ваша заявка тренера ещё на проверке. Пока можно войти через портал «Атлет»."
                : $"Ваш аккаунт относится к роли «{RoleName(account.Role)}», а выбран портал «{RoleName(expected)}».";
            return ServiceResult<OtpChallengeResponseDto>.Failure(message, StatusCodes.Status403Forbidden, errors);
        }

        if (!account.TwoFactorEnabled)
        {
            var session = new OtpChallengeResponseDto { RequiresTwoFactor = false }.FillAuth(account);
            session.Token = _jwt.GenerateToken(account);
            return ServiceResult<OtpChallengeResponseDto>.Success(session);
        }

        return await IssueLoginCodeAsync(account);
    }

    public async Task<ServiceResult<OtpChallengeResponseDto>> ResendLoginOtpAsync(ResendLoginOtpDto dto)
    {
        const string invalid = "Сессия входа недействительна. Введите email и пароль заново.";
        var previous = await _otpRepository.GetByChallengeTokenAsync((dto.ChallengeToken ?? string.Empty).Trim());
        if (previous is not { Purpose: OtpPurpose.Login2Fa, TargetUserId: { } userId }
            || _clock.UtcNow - previous.CreatedAt > LoginSessionLifetime)
        {
            return ServiceResult<OtpChallengeResponseDto>.Failure(invalid);
        }

        var user = await _users.GetByIdAsync(userId);
        return user == null || user.IsBlocked || user.DeletedAt != null
            ? ServiceResult<OtpChallengeResponseDto>.Failure(invalid)
            : await IssueLoginCodeAsync(user);
    }

    public async Task<ServiceResult<AuthResponseDto>> VerifyLoginOtpAsync(VerifyLoginOtpDto dto)
    {
        if (await _verifyValidator.CheckAsync<VerifyLoginOtpDto, AuthResponseDto>(dto) is { } invalid) return invalid;

        var mutated = false;
        return await _users.ExecuteInTransactionAsync(async () =>
        {
            var check = await _otp.ConsumeAsync(dto.ChallengeToken, OtpPurpose.Login2Fa, dto.Code);
            mutated = check.Mutated;
            if (check.Otp == null) return ServiceResult<AuthResponseDto>.Failure(check.Error!);

            var user = check.Otp.TargetUserId is { } id ? await _users.GetByIdForUpdateAsync(id) : null;
            if (user == null || user.IsBlocked || user.DeletedAt != null || user.Role != check.Otp.TargetRole)
            {
                return ServiceResult<AuthResponseDto>.Forbidden("Аккаунт изменился. Выполните вход заново.");
            }

            user.IsEmailVerified = true;
            await _users.SaveChangesAsync();
            return ServiceResult<AuthResponseDto>.Success(Session(user));
        }, r => r.IsSuccess || mutated);
    }

    /// <summary>Always reports success so that it cannot be used to discover accounts.</summary>
    public async Task<ServiceResult<ChallengeDto>> ForgotPasswordAsync(ForgotPasswordDto dto)
    {
        var email = (dto.Email ?? string.Empty).Trim().ToLowerInvariant();
        if (email.Length is 0 or > 150 || !email.Contains('@'))
        {
            return ServiceResult<ChallengeDto>.Failure("Укажите корректный Email.");
        }

        User? account = null;
        var prepared = await _users.ExecuteInTransactionAsync(async () =>
        {
            var throttle = await _otp.CheckThrottleAsync(email, OtpPurpose.PasswordReset);
            if (!throttle.IsSuccess) return throttle.As<IssuedOtp>();

            var user = await _users.GetByEmailForUpdateAsync(email);
            account = user is { IsRegistrationCompleted: true, IsBlocked: false, DeletedAt: null } ? user : null;
            var issued = await _otp.StageAsync(email, OtpPurpose.PasswordReset, account);
            await _users.SaveChangesAsync();
            return ServiceResult<IssuedOtp>.Success(issued);
        }, r => r.IsSuccess);

        if (!prepared.IsSuccess) return prepared.As<ChallengeDto>();

        if (account != null)
        {
            try
            {
                await _email.SendAsync(EmailTemplates.Code(email, account.Name, "восстановление пароля",
                    "Введите этот код, чтобы задать новый пароль. Если это были не вы, ничего не делайте.", prepared.Data!.Code));
            }
            catch (InvalidOperationException ex)
            {
                return ServiceResult<ChallengeDto>.Failure(ex.Message, StatusCodes.Status502BadGateway);
            }
        }

        return ServiceResult<ChallengeDto>.Success(Challenge(prepared.Data!));
    }

    public async Task<ServiceResult> ResetPasswordAsync(ResetPasswordDto dto)
    {
        var validation = await _resetValidator.ValidateAsync(dto);
        if (!validation.IsValid) return ServiceResult.Failure(validation.Errors[0].ErrorMessage);

        var mutated = false;
        var result = await _users.ExecuteInTransactionAsync(async () =>
        {
            var check = await _otp.ConsumeAsync(dto.ChallengeToken, OtpPurpose.PasswordReset, dto.Code);
            mutated = check.Mutated;
            if (check.Otp == null) return ServiceResult<bool>.Failure(check.Error!);

            var user = check.Otp.TargetUserId is { } id ? await _users.GetByIdForUpdateAsync(id) : null;
            if (user == null || user.IsBlocked || user.DeletedAt != null)
            {
                return ServiceResult<bool>.Failure("Восстановление недоступно для этого аккаунта.");
            }

            user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(dto.NewPassword);
            user.FailedLoginCount = 0;
            user.LockoutEndsAt = null;
            user.RevokeTokens();
            await _audit.StageAsync(user.Id, "password.reset", "User", user.Id);
            await _users.SaveChangesAsync();
            return ServiceResult<bool>.Success(true);
        }, r => r.IsSuccess || mutated);

        return result.IsSuccess
            ? ServiceResult.Ok("Пароль изменён. Войдите с новым паролем.")
            : ServiceResult.Failure(result.ErrorMessage!, result.StatusCode);
    }

    public async Task<ServiceResult<AuthResponseDto>> GetCurrentUserAsync(int userId)
    {
        var user = await _users.GetByIdAsync(userId);
        return user == null
            ? ServiceResult<AuthResponseDto>.NotFound("Пользователь не найден.")
            : ServiceResult<AuthResponseDto>.Success(new AuthResponseDto().FillAuth(user));
    }

    public async Task<ServiceResult<AuthResponseDto>> UpdateProfileAsync(int userId, UpdateProfileDto dto)
    {
        if (await _profileValidator.CheckAsync<UpdateProfileDto, AuthResponseDto>(dto) is { } invalid) return invalid;

        return await _users.ExecuteInTransactionAsync(async () =>
        {
            var user = await _users.GetByIdForUpdateAsync(userId);
            if (user == null) return ServiceResult<AuthResponseDto>.NotFound("Пользователь не найден.");

            var changesSecurity = !string.IsNullOrEmpty(dto.NewPassword)
                || (dto.TwoFactorEnabled is { } wanted && wanted != user.TwoFactorEnabled);
            if (changesSecurity && !PasswordMatches(user, dto.CurrentPassword))
            {
                return ServiceResult<AuthResponseDto>.Failure("Неверный текущий пароль.");
            }

            if (dto.PhoneNumber != null)
            {
                string? phone = PhoneNumberHelper.TryNormalize(dto.PhoneNumber, out var normalized) ? normalized : null;
                if (phone != null && await _users.PhoneExistsAsync(phone, user.Id))
                {
                    return ServiceResult<AuthResponseDto>.Conflict("Этот номер телефона уже привязан к другому аккаунту.");
                }
                if (phone != user.PhoneNumber) user.IsPhoneVerified = false;
                user.PhoneNumber = phone;
            }

            user.Name = dto.Name.Trim();
            user.TwoFactorEnabled = dto.TwoFactorEnabled ?? user.TwoFactorEnabled;

            if (!string.IsNullOrEmpty(dto.NewPassword))
            {
                user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(dto.NewPassword);
                user.RevokeTokens();
                await _audit.StageAsync(user.Id, "password.changed", "User", user.Id);
            }

            var card = await _trainers.GetByUserIdTrackingAsync(user.Id);
            if (card != null) card.Name = user.Name;

            await _users.SaveChangesAsync();
            // A fresh token keeps the current session alive after the stamp rotated.
            return ServiceResult<AuthResponseDto>.Success(Session(user));
        }, r => r.IsSuccess);
    }

    public async Task<ServiceResult<ChallengeDto>> RequestEmailChangeAsync(int userId, RequestEmailChangeDto dto)
    {
        var email = (dto.NewEmail ?? string.Empty).Trim().ToLowerInvariant();
        var user = await _users.GetByIdAsync(userId);
        if (user == null) return ServiceResult<ChallengeDto>.NotFound("Пользователь не найден.");
        if (!PasswordMatches(user, dto.CurrentPassword)) return ServiceResult<ChallengeDto>.Failure("Неверный текущий пароль.");

        var deliverable = await _emailVerifier.VerifyDeliverableAsync(email);
        if (!deliverable.IsValid) return ServiceResult<ChallengeDto>.Failure(deliverable.ErrorMessage!);

        var taken = false;
        var prepared = await _users.ExecuteInTransactionAsync(async () =>
        {
            var throttle = await _otp.CheckThrottleAsync(email, OtpPurpose.EmailChange);
            if (!throttle.IsSuccess) return throttle.As<IssuedOtp>();
            taken = await _users.GetByEmailAsync(email) != null;
            var issued = await _otp.StageAsync(email, OtpPurpose.EmailChange, user);
            await _users.SaveChangesAsync();
            return ServiceResult<IssuedOtp>.Success(issued);
        }, r => r.IsSuccess);

        if (!prepared.IsSuccess) return prepared.As<ChallengeDto>();

        if (!taken)
        {
            try
            {
                await _email.SendAsync(EmailTemplates.Code(email, user.Name, "смена Email",
                    "Введите этот код, чтобы привязать новый адрес.", prepared.Data!.Code));
            }
            catch (InvalidOperationException ex)
            {
                return ServiceResult<ChallengeDto>.Failure(ex.Message, StatusCodes.Status502BadGateway);
            }
        }

        return ServiceResult<ChallengeDto>.Success(Challenge(prepared.Data!));
    }

    public async Task<ServiceResult<AuthResponseDto>> ConfirmEmailChangeAsync(int userId, ConfirmEmailChangeDto dto)
    {
        var mutated = false;
        return await _users.ExecuteInTransactionAsync(async () =>
        {
            var check = await _otp.ConsumeAsync(dto.ChallengeToken ?? string.Empty, OtpPurpose.EmailChange, dto.Code ?? string.Empty);
            mutated = check.Mutated;
            if (check.Otp == null) return ServiceResult<AuthResponseDto>.Failure(check.Error!);
            if (check.Otp.TargetUserId != userId) return ServiceResult<AuthResponseDto>.Forbidden("Это не ваш запрос.");

            var user = await _users.GetByIdForUpdateAsync(userId);
            if (user == null || await _users.GetByEmailAsync(check.Otp.TargetEmail) != null)
            {
                return ServiceResult<AuthResponseDto>.Conflict("Этот адрес недоступен.");
            }

            await _audit.StageAsync(user.Id, "email.changed", "User", user.Id, $"{user.Email} -> {check.Otp.TargetEmail}");
            user.Email = check.Otp.TargetEmail;
            user.IsEmailVerified = true;
            user.RevokeTokens();
            await _users.SaveChangesAsync();
            return ServiceResult<AuthResponseDto>.Success(Session(user));
        }, r => r.IsSuccess || mutated);
    }

    public async Task<ServiceResult> DeleteOwnAccountAsync(int userId, DeleteAccountDto dto)
    {
        var user = await _users.GetByIdAsync(userId);
        if (user == null) return ServiceResult.Failure("Пользователь не найден.", StatusCodes.Status404NotFound);
        if (!PasswordMatches(user, dto.CurrentPassword)) return ServiceResult.Failure("Неверный текущий пароль.");
        if (user.Role == UserRole.Admin)
        {
            return ServiceResult.Failure("Аккаунт администратора удаляет другой администратор.");
        }

        return await _cleanup.AnonymizeAsync(userId, userId);
    }

    private async Task<ServiceResult<OtpChallengeResponseDto>> IssueLoginCodeAsync(User user)
    {
        var email = user.Email.Trim().ToLowerInvariant();
        var prepared = await _users.ExecuteInTransactionAsync(async () =>
        {
            var throttle = await _otp.CheckThrottleAsync(email, OtpPurpose.Login2Fa);
            if (!throttle.IsSuccess) return throttle.As<IssuedOtp>();
            var issued = await _otp.StageAsync(email, OtpPurpose.Login2Fa, user);
            await _users.SaveChangesAsync();
            return ServiceResult<IssuedOtp>.Success(issued);
        }, r => r.IsSuccess);

        if (!prepared.IsSuccess) return prepared.As<OtpChallengeResponseDto>();

        try
        {
            await _email.SendAsync(EmailTemplates.Code(email, user.Name, "код для входа",
                "Введите этот код, чтобы завершить вход. Если это были не вы, смените пароль.", prepared.Data!.Code));
        }
        catch (InvalidOperationException ex)
        {
            await _users.ExecuteInTransactionAsync(async () =>
            {
                await _otp.RevokeAsync(prepared.Data!.ChallengeToken);
                return true;
            });
            return ServiceResult<OtpChallengeResponseDto>.Failure(ex.Message, StatusCodes.Status502BadGateway);
        }

        return ServiceResult<OtpChallengeResponseDto>.Success(new OtpChallengeResponseDto
        {
            ChallengeToken = prepared.Data!.ChallengeToken,
            MaskedTarget = PhoneNumberHelper.MaskEmail(email),
            Email = email,
            Name = user.Name,
            Role = user.Role.ToString(),
            ExpiresInSeconds = OtpCryptoHelper.OtpExpirySeconds,
            ResendCooldownSeconds = OtpCryptoHelper.OtpResendCooldownSeconds
        });
    }

    private AuthResponseDto Session(User user)
    {
        var response = new AuthResponseDto().FillAuth(user);
        response.Token = _jwt.GenerateToken(user);
        return response;
    }

    private static ChallengeDto Challenge(IssuedOtp issued) =>
        new(issued.ChallengeToken, OtpCryptoHelper.OtpExpirySeconds, OtpCryptoHelper.OtpResendCooldownSeconds);

    private static bool PasswordMatches(User user, string? password) =>
        !string.IsNullOrEmpty(password) && BCrypt.Net.BCrypt.Verify(password, user.PasswordHash);

    private static string RoleName(UserRole role) => role switch
    {
        UserRole.Admin => "Админ",
        UserRole.Trainer => "Тренер",
        _ => "Атлет"
    };
}
