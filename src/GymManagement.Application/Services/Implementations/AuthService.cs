using System.Net;
using System.Text;
using FluentValidation;
using GymManagementApi.DTOs;
using GymManagementApi.Models;
using GymManagementApi.Repositories.Interfaces;
using GymManagementApi.Services.Interfaces;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;

namespace GymManagementApi.Services.Implementations;

public class AuthService : IAuthService
{
    private const int OtpExpirySeconds = OtpCryptoHelper.OtpExpirySeconds;
    private const int OtpResendCooldownSeconds = OtpCryptoHelper.OtpResendCooldownSeconds;
    private const int OtpMaxAttempts = OtpCryptoHelper.OtpMaxAttempts;
    private const int RegistrationSessionLifetimeSeconds = 1800;

    private readonly IUserRepository _userRepository;
    private readonly ITrainerRepository _trainerRepository;
    private readonly IStaffInviteRepository _staffInviteRepository;
    private readonly IPhoneOtpRepository _otpRepository;
    private readonly IJwtService _jwtService;
    private readonly IOtpDeliveryService _otpDelivery;
    private readonly IEmailVerificationService _emailVerifier;
    private readonly byte[] _otpHmacKey;
    private readonly IValidator<StartRegisterDto> _startRegisterValidator;
    private readonly IValidator<VerifyRegisterEmailDto> _verifyRegisterEmailValidator;
    private readonly IValidator<CompleteRegisterDto> _completeRegisterValidator;
    private readonly IValidator<CreateStaffAccountDto> _createStaffValidator;
    private readonly IValidator<LoginDto> _loginValidator;
    private readonly IValidator<VerifyLoginOtpDto> _verifyLoginOtpValidator;

    public AuthService(
        IUserRepository userRepository,
        ITrainerRepository trainerRepository,
        IStaffInviteRepository staffInviteRepository,
        IPhoneOtpRepository otpRepository,
        IJwtService jwtService,
        IOtpDeliveryService otpDelivery,
        IEmailVerificationService emailVerifier,
        IConfiguration configuration,
        IValidator<StartRegisterDto> startRegisterValidator,
        IValidator<VerifyRegisterEmailDto> verifyRegisterEmailValidator,
        IValidator<CompleteRegisterDto> completeRegisterValidator,
        IValidator<CreateStaffAccountDto> createStaffValidator,
        IValidator<LoginDto> loginValidator,
        IValidator<VerifyLoginOtpDto> verifyLoginOtpValidator)
    {
        _userRepository = userRepository;
        _trainerRepository = trainerRepository;
        _staffInviteRepository = staffInviteRepository;
        _otpRepository = otpRepository;
        _jwtService = jwtService;
        _otpDelivery = otpDelivery;
        _emailVerifier = emailVerifier;
        _otpHmacKey = OtpCryptoHelper.ResolveHmacKey(configuration["Jwt:Key"]);
        _startRegisterValidator = startRegisterValidator;
        _verifyRegisterEmailValidator = verifyRegisterEmailValidator;
        _completeRegisterValidator = completeRegisterValidator;
        _createStaffValidator = createStaffValidator;
        _loginValidator = loginValidator;
        _verifyLoginOtpValidator = verifyLoginOtpValidator;
    }

    public async Task<ServiceResult<OtpChallengeResponseDto>> StartRegisterAsync(StartRegisterDto dto)
    {
        var validation = await _startRegisterValidator.ValidateAsync(dto);
        if (!validation.IsValid)
        {
            return ServiceResult<OtpChallengeResponseDto>.Failure(
                validation.Errors[0].ErrorMessage,
                StatusCodes.Status400BadRequest,
                validation.ToDictionary());
        }

        var email = dto.Email.Trim().ToLowerInvariant();
        var cleanName = dto.Name.Trim();
        var nowUtc = DateTime.UtcNow;
        var nowUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds();

        var existingQuick = await _userRepository.GetByEmailAsync(email);
        if (existingQuick != null && existingQuick.IsRegistrationCompleted)
        {
            return ServiceResult<OtpChallengeResponseDto>.Failure(
                "Пользователь с таким email адресом уже зарегистрирован. Войдите в систему.",
                StatusCodes.Status409Conflict);
        }

        var deliverCheck = await _emailVerifier.VerifyDeliverableAsync(email);
        if (!deliverCheck.IsValid)
        {
            var errMsg = deliverCheck.ErrorMessage ?? "Укажите реальный существующий Email адрес.";
            return ServiceResult<OtpChallengeResponseDto>.Failure(
                errMsg,
                StatusCodes.Status400BadRequest,
                new Dictionary<string, string[]> { ["email"] = new[] { errMsg } });
        }

        var plainCode = OtpCryptoHelper.GenerateCode();
        var salt = OtpCryptoHelper.GenerateSalt();
        var hash = OtpCryptoHelper.ComputeHash(_otpHmacKey, salt, plainCode);
        var challengeToken = OtpCryptoHelper.GenerateToken(24);
        int userId = 0;

        var dbPrep = await _userRepository.ExecuteInTransactionAsync(async () =>
        {
            await _userRepository.DeleteStalePendingUsersAsync(nowUtc.AddHours(-24));

            var existing = await _userRepository.GetByEmailForUpdateAsync(email);
            if (existing != null && existing.IsRegistrationCompleted)
            {
                return ServiceResult<bool>.Failure(
                    "Пользователь с таким email адресом уже зарегистрирован. Войдите в систему.",
                    StatusCodes.Status409Conflict);
            }

            var cooldownCheck = await CheckEmailCooldownAsync(email, OtpPurpose.Register, nowUnix);
            if (!cooldownCheck.IsSuccess)
            {
                return ServiceResult<bool>.Failure(
                    cooldownCheck.ErrorMessage ?? "Подождите перед повторной отправкой кода.",
                    cooldownCheck.StatusCode,
                    cooldownCheck.ValidationErrors);
            }

            if (existing == null)
            {
                existing = new User
                {
                    Name = cleanName,
                    Email = email,
                    PhoneNumber = null,
                    IsPhoneVerified = false,
                    IsEmailVerified = false,
                    IsRegistrationCompleted = false,
                    RegistrationToken = null,
                    RegistrationTokenExpiresAtUnix = 0,
                    TwoFactorEnabled = true,
                    PasswordHash = string.Empty,
                    Role = UserRole.User,
                    Balance = 0m,
                    CreatedAt = nowUtc
                };
                await _userRepository.AddAsync(existing);
                await _userRepository.SaveChangesAsync();
            }
            else
            {
                existing.Name = cleanName;
                existing.IsEmailVerified = false;
                existing.RegistrationToken = null;
                existing.RegistrationTokenExpiresAtUnix = 0;
            }

            userId = existing.Id;
            await _otpRepository.MarkPreviousUnusedByEmailAsUsedAsync(email, OtpPurpose.Register);

            await _otpRepository.AddAsync(new PhoneOtp
            {
                TargetEmail = email,
                Channel = "Email",
                Purpose = OtpPurpose.Register,
                CodeSalt = salt,
                CodeHash = hash,
                ChallengeToken = challengeToken,
                TargetUserId = existing.Id,
                TargetRole = null,
                ExpiresAt = nowUtc.AddSeconds(OtpExpirySeconds),
                ExpiresAtUnix = nowUnix + OtpExpirySeconds,
                FailedAttempts = 0,
                MaxAttempts = OtpMaxAttempts,
                IsUsed = false,
                CreatedAt = nowUtc,
                CreatedAtUnix = nowUnix
            });

            await _userRepository.SaveChangesAsync();
            return ServiceResult<bool>.Success(true);
        }, r => r.IsSuccess);

        if (!dbPrep.IsSuccess)
        {
            return ServiceResult<OtpChallengeResponseDto>.Failure(
                dbPrep.ErrorMessage ?? "Не удалось сохранить заявку на регистрацию.",
                dbPrep.StatusCode,
                dbPrep.ValidationErrors);
        }

        return await DispatchEmailOtpAsync(
            recipientEmail: email,
            recipientName: cleanName,
            plainCode: plainCode,
            challengeToken: challengeToken,
            purpose: OtpPurpose.Register,
            userId: userId,
            targetRole: null);
    }

    public async Task<ServiceResult<VerifyRegisterEmailResponseDto>> VerifyRegisterEmailAsync(VerifyRegisterEmailDto dto)
    {
        var validation = await _verifyRegisterEmailValidator.ValidateAsync(dto);
        if (!validation.IsValid)
        {
            return ServiceResult<VerifyRegisterEmailResponseDto>.Failure(
                validation.Errors[0].ErrorMessage,
                StatusCodes.Status400BadRequest,
                validation.ToDictionary());
        }

        var token = dto.ChallengeToken.Trim();
        var code = dto.Code.Trim();
        var nowUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var otpMutated = false;

        return await _userRepository.ExecuteInTransactionAsync(async () =>
        {
            var otp = await _otpRepository.GetByChallengeTokenForUpdateAsync(token);
            if (otp == null || otp.Purpose != OtpPurpose.Register)
            {
                return ServiceResult<VerifyRegisterEmailResponseDto>.Failure(
                    "Сессия подтверждения Email не найдена. Запросите код заново.",
                    StatusCodes.Status400BadRequest);
            }

            if (otp.IsUsed || otp.FailedAttempts >= otp.MaxAttempts)
            {
                return ServiceResult<VerifyRegisterEmailResponseDto>.Failure(
                    "Этот код уже использован или заблокирован. Запросите новый код.",
                    StatusCodes.Status400BadRequest);
            }

            if (IsOtpExpired(otp))
            {
                return ServiceResult<VerifyRegisterEmailResponseDto>.Failure(
                    "Срок действия кода истёк. Запросите новый код.",
                    StatusCodes.Status400BadRequest);
            }

            if (!OtpCryptoHelper.VerifyHash(_otpHmacKey, otp.CodeSalt, code, otp.CodeHash))
            {
                otp.FailedAttempts += 1;
                if (otp.FailedAttempts >= otp.MaxAttempts)
                {
                    otp.IsUsed = true;
                }
                otpMutated = true;
                await _otpRepository.SaveChangesAsync();

                var left = otp.MaxAttempts - otp.FailedAttempts;
                var msg = left <= 0
                    ? "Превышено число попыток ввода кода. Запросите новый код."
                    : $"Неверный код. Осталось попыток: {left}.";
                return ServiceResult<VerifyRegisterEmailResponseDto>.Failure(msg, StatusCodes.Status400BadRequest);
            }

            var user = otp.TargetUserId.HasValue
                ? await _userRepository.GetByIdForUpdateAsync(otp.TargetUserId.Value)
                : await _userRepository.GetByEmailForUpdateAsync(otp.TargetEmail);

            if (user == null)
            {
                return ServiceResult<VerifyRegisterEmailResponseDto>.Failure(
                    "Пользователь для подтверждения не найден.",
                    StatusCodes.Status404NotFound);
            }

            if (user.IsRegistrationCompleted)
            {
                return ServiceResult<VerifyRegisterEmailResponseDto>.Failure(
                    "Регистрация для этого email уже завершена. Войдите в систему.",
                    StatusCodes.Status409Conflict);
            }

            otp.IsUsed = true;
            otpMutated = true;

            var registrationToken = OtpCryptoHelper.GenerateToken(24);
            user.IsEmailVerified = true;
            user.RegistrationToken = registrationToken;
            user.RegistrationTokenExpiresAtUnix = nowUnix + RegistrationSessionLifetimeSeconds;

            await _userRepository.SaveChangesAsync();

            return ServiceResult<VerifyRegisterEmailResponseDto>.Success(new VerifyRegisterEmailResponseDto
            {
                Verified = true,
                RegistrationToken = registrationToken,
                UserId = user.Id,
                Name = user.Name,
                Email = user.Email
            });
        }, r => r.IsSuccess || otpMutated);
    }

    public async Task<ServiceResult<AuthResponseDto>> CompleteRegisterAsync(CompleteRegisterDto dto)
    {
        var validation = await _completeRegisterValidator.ValidateAsync(dto);
        if (!validation.IsValid)
        {
            return ServiceResult<AuthResponseDto>.Failure(
                validation.Errors[0].ErrorMessage,
                StatusCodes.Status400BadRequest,
                validation.ToDictionary());
        }

        if (dto.Role == UserRole.Admin)
        {
            return ServiceResult<AuthResponseDto>.Failure(
                "Регистрация администратора недоступна через публичную форму.",
                StatusCodes.Status403Forbidden);
        }

        if (dto.Role == UserRole.Trainer && !string.IsNullOrWhiteSpace(dto.ImageUrl) && !MediaUrlValidator.IsSafeImageUrl(dto.ImageUrl))
        {
            return ServiceResult<AuthResponseDto>.Failure(
                "Некорректная или небезопасная ссылка на изображение.",
                StatusCodes.Status400BadRequest);
        }

        var token = dto.RegistrationToken.Trim();
        var normalizedInvite = dto.InviteCode?.Trim().ToUpperInvariant();
        var nowUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds();

        return await _userRepository.ExecuteInTransactionAsync(async () =>
        {
            var user = await _userRepository.GetByRegistrationTokenForUpdateAsync(token);
            if (user == null || user.IsRegistrationCompleted || !user.IsEmailVerified)
            {
                return ServiceResult<AuthResponseDto>.Failure(
                    "Сессия выбора роли не найдена. Подтвердите Email заново.",
                    StatusCodes.Status400BadRequest);
            }

            if (user.RegistrationTokenExpiresAtUnix <= nowUnix)
            {
                return ServiceResult<AuthResponseDto>.Failure(
                    "Время выбора роли истекло. Подтвердите Email заново.",
                    StatusCodes.Status400BadRequest);
            }

            StaffInvite? invite = null;
            var isTrainerInviteFlow = dto.Role == UserRole.Trainer && !string.IsNullOrWhiteSpace(normalizedInvite);
            var isTrainerRequestFlow = dto.Role == UserRole.Trainer && string.IsNullOrWhiteSpace(normalizedInvite);

            if (isTrainerInviteFlow)
            {
                invite = await _staffInviteRepository.GetByCodeForUpdateAsync(normalizedInvite!);
                if (invite == null)
                {
                    return ServiceResult<AuthResponseDto>.Failure(
                        "Неверный инвайт-код тренера. Оставьте поле пустым, чтобы отправить заявку администратору.",
                        StatusCodes.Status403Forbidden);
                }

                if (invite.Role != UserRole.Trainer)
                {
                    return ServiceResult<AuthResponseDto>.Failure(
                        "Этот инвайт-код не предназначен для роли «Тренер».",
                        StatusCodes.Status403Forbidden);
                }

                if (!invite.IsActive || invite.UsedCount >= invite.MaxUses || (invite.ExpiresAt.HasValue && EnsureUtc(invite.ExpiresAt.Value) <= DateTime.UtcNow))
                {
                    return ServiceResult<AuthResponseDto>.Failure(
                        "Инвайт-код отозван, истёк или уже исчерпал лимит использований.",
                        StatusCodes.Status403Forbidden);
                }
            }

            user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(dto.Password);
            user.TwoFactorEnabled = true;
            user.IsRegistrationCompleted = true;
            user.RegistrationToken = null;
            user.RegistrationTokenExpiresAtUnix = 0;

            var resolvedSpecialization = string.Empty;
            var expYears = dto.ExperienceYears ?? 0;
            var cleanBio = string.IsNullOrWhiteSpace(dto.Bio) ? string.Empty : dto.Bio.Trim();

            if (dto.Role == UserRole.Trainer)
            {
                TrainerActivityCatalog.TryResolve(dto.ActivityType, dto.Specialization, out _, out resolvedSpecialization);
                user.RequestedSpecialization = resolvedSpecialization;
                user.RequestedExperienceYears = expYears;
                user.RequestedBio = string.IsNullOrEmpty(cleanBio) ? null : cleanBio;
                user.TrainerRequestedAt = DateTime.UtcNow;
            }

            if (isTrainerInviteFlow)
            {
                user.Role = UserRole.Trainer;
                user.Balance = 0m;
                user.TrainerApprovalStatus = "Approved";
            }
            else if (isTrainerRequestFlow)
            {
                // Public trainer choice creates an application awaiting Admin approval (safe until approved)
                user.Role = UserRole.User;
                user.Balance = 150.0m;
                user.TrainerApprovalStatus = "Pending";
            }
            else
            {
                user.Role = UserRole.User;
                user.Balance = 150.0m;
                user.TrainerApprovalStatus = "None";
            }

            await _userRepository.SaveChangesAsync();

            if (isTrainerInviteFlow)
            {
                var imageUrl = string.IsNullOrWhiteSpace(dto.ImageUrl)
                    ? "/images/coaches/alex.jpg"
                    : dto.ImageUrl.Trim();

                await _trainerRepository.AddAsync(new Trainer
                {
                    Name = user.Name,
                    Specialization = resolvedSpecialization,
                    ExperienceYears = expYears,
                    Bio = cleanBio,
                    ImageUrl = imageUrl,
                    Rating = 5.0,
                    SessionsCount = 0,
                    ReviewsCount = 0,
                    UserId = user.Id
                });
            }

            if (invite != null)
            {
                invite.UsedCount += 1;
                invite.UsedByEmail = user.Email;
                invite.UsedAt = DateTime.UtcNow;
                if (invite.UsedCount >= invite.MaxUses)
                {
                    invite.IsActive = false;
                }
            }

            await _userRepository.SaveChangesAsync();
            return ServiceResult<AuthResponseDto>.Success(BuildAuthResponse(user));
        }, r => r.IsSuccess);
    }

    public async Task<ServiceResult<UserSummaryDto>> CreateStaffAccountAsync(CreateStaffAccountDto dto)
    {
        var validation = await _createStaffValidator.ValidateAsync(dto);
        if (!validation.IsValid)
        {
            return ServiceResult<UserSummaryDto>.Failure(
                validation.Errors[0].ErrorMessage,
                StatusCodes.Status400BadRequest,
                validation.ToDictionary());
        }

        string? normalizedPhone = null;
        if (!string.IsNullOrWhiteSpace(dto.PhoneNumber))
        {
            if (!PhoneNumberHelper.TryNormalize(dto.PhoneNumber, out var parsedPhone))
            {
                return ServiceResult<UserSummaryDto>.Failure("Укажите корректный номер телефона.", StatusCodes.Status400BadRequest);
            }
            normalizedPhone = parsedPhone;
        }

        if (!string.IsNullOrWhiteSpace(dto.ImageUrl) && !MediaUrlValidator.IsSafeImageUrl(dto.ImageUrl))
        {
            return ServiceResult<UserSummaryDto>.Failure("Некорректная или небезопасная ссылка на изображение.", StatusCodes.Status400BadRequest);
        }

        var email = dto.Email.Trim().ToLowerInvariant();
        var cleanName = dto.Name.Trim();

        return await _userRepository.ExecuteInTransactionAsync(async () =>
        {
            var existingByEmail = await _userRepository.GetByEmailForUpdateAsync(email);
            if (existingByEmail != null && existingByEmail.IsRegistrationCompleted)
            {
                return ServiceResult<UserSummaryDto>.Failure("Пользователь с таким email адресом уже существует.", StatusCodes.Status409Conflict);
            }

            if (!string.IsNullOrWhiteSpace(normalizedPhone) && await _userRepository.PhoneExistsAsync(normalizedPhone))
            {
                return ServiceResult<UserSummaryDto>.Failure("Этот номер телефона уже привязан к другому аккаунту.", StatusCodes.Status409Conflict);
            }

            User user;
            if (existingByEmail == null)
            {
                user = new User
                {
                    Name = cleanName,
                    Email = email,
                    PhoneNumber = normalizedPhone,
                    IsPhoneVerified = !string.IsNullOrWhiteSpace(normalizedPhone),
                    IsEmailVerified = true,
                    IsRegistrationCompleted = true,
                    TwoFactorEnabled = !email.EndsWith("@gym.com", StringComparison.OrdinalIgnoreCase),
                    PasswordHash = BCrypt.Net.BCrypt.HashPassword(dto.Password),
                    Role = dto.Role,
                    Balance = 0m,
                    CreatedAt = DateTime.UtcNow
                };
                await _userRepository.AddAsync(user);
            }
            else
            {
                user = existingByEmail;
                user.Name = cleanName;
                user.PhoneNumber = normalizedPhone;
                user.IsPhoneVerified = !string.IsNullOrWhiteSpace(normalizedPhone);
                user.IsEmailVerified = true;
                user.IsRegistrationCompleted = true;
                user.RegistrationToken = null;
                user.RegistrationTokenExpiresAtUnix = 0;
                user.TwoFactorEnabled = !email.EndsWith("@gym.com", StringComparison.OrdinalIgnoreCase);
                user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(dto.Password);
                user.Role = dto.Role;
                user.Balance = 0m;
            }

            await _userRepository.SaveChangesAsync();

            if (dto.Role == UserRole.Trainer)
            {
                var spec = string.IsNullOrWhiteSpace(dto.Specialization)
                    ? "Personal Training & Strength"
                    : dto.Specialization.Trim();
                var imageUrl = string.IsNullOrWhiteSpace(dto.ImageUrl)
                    ? "/images/coaches/alex.jpg"
                    : dto.ImageUrl.Trim();

                await _trainerRepository.AddAsync(new Trainer
                {
                    Name = user.Name,
                    Specialization = spec,
                    ExperienceYears = dto.ExperienceYears,
                    Bio = (dto.Bio ?? "Сертифицированный тренер APEX GYM.").Trim(),
                    ImageUrl = imageUrl,
                    Rating = 5.0,
                    SessionsCount = 0,
                    ReviewsCount = 0,
                    UserId = user.Id
                });
                await _userRepository.SaveChangesAsync();
            }

            return ServiceResult<UserSummaryDto>.Success(new UserSummaryDto
            {
                Id = user.Id,
                Name = user.Name,
                Email = user.Email,
                PhoneNumber = user.PhoneNumber,
                IsPhoneVerified = user.IsPhoneVerified,
                IsEmailVerified = user.IsEmailVerified,
                IsRegistrationCompleted = user.IsRegistrationCompleted,
                TwoFactorEnabled = user.TwoFactorEnabled,
                Role = user.Role.ToString(),
                Balance = user.Balance,
                CreatedAt = user.CreatedAt
            }, StatusCodes.Status201Created);
        }, r => r.IsSuccess);
    }

    public async Task<ServiceResult<OtpChallengeResponseDto>> LoginAsync(LoginDto dto)
    {
        var validation = await _loginValidator.ValidateAsync(dto);
        if (!validation.IsValid)
        {
            return ServiceResult<OtpChallengeResponseDto>.Failure(
                validation.Errors[0].ErrorMessage,
                StatusCodes.Status400BadRequest,
                validation.ToDictionary());
        }

        var email = dto.Email.Trim().ToLowerInvariant();
        var user = await _userRepository.GetByEmailAsync(email);
        if (user == null)
        {
            return ServiceResult<OtpChallengeResponseDto>.Failure("Invalid email or password.", StatusCodes.Status401Unauthorized);
        }

        if (!user.IsRegistrationCompleted || string.IsNullOrWhiteSpace(user.PasswordHash))
        {
            return ServiceResult<OtpChallengeResponseDto>.Failure(
                "Регистрация этого email ещё не завершена. Откройте «Регистрация», введите код из письма и выберите роль.",
                StatusCodes.Status403Forbidden,
                new Dictionary<string, string[]> { ["registrationPending"] = new[] { "true" } });
        }

        if (!BCrypt.Net.BCrypt.Verify(dto.Password, user.PasswordHash))
        {
            return ServiceResult<OtpChallengeResponseDto>.Failure("Invalid email or password.", StatusCodes.Status401Unauthorized);
        }

        if (dto.ExpectedRole.HasValue && user.Role != dto.ExpectedRole.Value)
        {
            var portalErrors = new Dictionary<string, string[]>
            {
                ["actualRole"] = new[] { user.Role.ToString() }
            };
            if (dto.ExpectedRole.Value == UserRole.Trainer &&
                user.Role == UserRole.User &&
                string.Equals(user.TrainerApprovalStatus, "Pending", StringComparison.OrdinalIgnoreCase))
            {
                return ServiceResult<OtpChallengeResponseDto>.Failure(
                    "Ваша заявка на роль «Тренер» ещё на проверке у администратора. Вы можете пока войти через портал «Атлет».",
                    StatusCodes.Status403Forbidden,
                    portalErrors);
            }
            return ServiceResult<OtpChallengeResponseDto>.Failure(
                $"Ваш аккаунт относится к роли «{FormatRoleRu(user.Role)}», а выбран портал «{FormatRoleRu(dto.ExpectedRole.Value)}». Переключите вкладку портала сверху.",
                StatusCodes.Status403Forbidden,
                portalErrors);
        }

        if (!user.TwoFactorEnabled)
        {
            return ServiceResult<OtpChallengeResponseDto>.Success(new OtpChallengeResponseDto
            {
                RequiresTwoFactor = false,
                Channel = "Direct",
                MaskedTarget = PhoneNumberHelper.MaskEmail(user.Email),
                Purpose = OtpPurpose.Login2Fa.ToString(),
                Role = user.Role.ToString(),
                ExpiresInSeconds = 0,
                ResendCooldownSeconds = 0,
                Token = _jwtService.GenerateToken(user),
                UserId = user.Id,
                Name = user.Name,
                Email = user.Email,
                PhoneNumber = user.PhoneNumber,
                IsPhoneVerified = user.IsPhoneVerified,
                TwoFactorEnabled = user.TwoFactorEnabled,
                Balance = user.Balance,
                TrainerApprovalStatus = user.TrainerApprovalStatus,
                RequestedSpecialization = user.RequestedSpecialization,
                RequestedExperienceYears = user.RequestedExperienceYears
            });
        }

        return await IssueEmailLoginOtpAsync(user);
    }

    public async Task<ServiceResult<OtpChallengeResponseDto>> ResendLoginOtpAsync(ResendLoginOtpDto dto)
    {
        var token = (dto.ChallengeToken ?? string.Empty).Trim();
        if (string.IsNullOrEmpty(token))
        {
            return ServiceResult<OtpChallengeResponseDto>.Failure("Сессия входа не найдена. Выполните вход заново.", StatusCodes.Status400BadRequest);
        }

        var prev = await _otpRepository.GetByChallengeTokenAsync(token);
        if (prev == null || prev.Purpose != OtpPurpose.Login2Fa || !prev.TargetUserId.HasValue)
        {
            return ServiceResult<OtpChallengeResponseDto>.Failure("Сессия подтверждения недействительна. Введите пароль заново.", StatusCodes.Status400BadRequest);
        }

        var nowUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        if (nowUnix - GetCreatedUnix(prev) > 15 * 60)
        {
            return ServiceResult<OtpChallengeResponseDto>.Failure("Время сессии истекло. Введите email и пароль заново.", StatusCodes.Status400BadRequest);
        }

        var targetEmail = (prev.TargetEmail ?? string.Empty).Trim().ToLowerInvariant();
        var cooldownCheck = await CheckEmailCooldownAsync(targetEmail, OtpPurpose.Login2Fa, nowUnix);
        if (!cooldownCheck.IsSuccess)
        {
            return cooldownCheck;
        }

        var user = await _userRepository.GetByIdAsync(prev.TargetUserId.Value);
        if (user == null)
        {
            return ServiceResult<OtpChallengeResponseDto>.Failure("Пользователь не найден.", StatusCodes.Status404NotFound);
        }

        var trackedPrev = await _otpRepository.GetByChallengeTokenForUpdateAsync(token);
        if (trackedPrev != null && !trackedPrev.IsUsed)
        {
            trackedPrev.IsUsed = true;
            await _otpRepository.SaveChangesAsync();
        }

        return await IssueEmailLoginOtpAsync(user);
    }

    public async Task<ServiceResult<AuthResponseDto>> VerifyLoginOtpAsync(VerifyLoginOtpDto dto)
    {
        var validation = await _verifyLoginOtpValidator.ValidateAsync(dto);
        if (!validation.IsValid)
        {
            return ServiceResult<AuthResponseDto>.Failure(
                validation.Errors[0].ErrorMessage,
                StatusCodes.Status400BadRequest,
                validation.ToDictionary());
        }

        var token = dto.ChallengeToken.Trim();
        var code = dto.Code.Trim();
        bool otpMutated = false;

        return await _userRepository.ExecuteInTransactionAsync(async () =>
        {
            var otp = await _otpRepository.GetByChallengeTokenForUpdateAsync(token);
            if (otp == null || otp.Purpose != OtpPurpose.Login2Fa || !otp.TargetUserId.HasValue)
            {
                return ServiceResult<AuthResponseDto>.Failure("Сессия подтверждения не найдена. Войдите заново.", StatusCodes.Status400BadRequest);
            }

            if (otp.IsUsed || otp.FailedAttempts >= otp.MaxAttempts)
            {
                return ServiceResult<AuthResponseDto>.Failure("Этот код уже использован или заблокирован. Запросите новый код.", StatusCodes.Status400BadRequest);
            }

            if (IsOtpExpired(otp))
            {
                return ServiceResult<AuthResponseDto>.Failure("Срок действия кода истёк. Запросите новый код.", StatusCodes.Status400BadRequest);
            }

            if (!OtpCryptoHelper.VerifyHash(_otpHmacKey, otp.CodeSalt, code, otp.CodeHash))
            {
                otp.FailedAttempts += 1;
                if (otp.FailedAttempts >= otp.MaxAttempts)
                {
                    otp.IsUsed = true;
                }
                otpMutated = true;
                await _otpRepository.SaveChangesAsync();

                var left = otp.MaxAttempts - otp.FailedAttempts;
                var msg = left <= 0
                    ? "Превышено число попыток ввода кода. Запросите новый код."
                    : $"Неверный код. Осталось попыток: {left}.";
                return ServiceResult<AuthResponseDto>.Failure(msg, StatusCodes.Status400BadRequest);
            }

            var user = await _userRepository.GetByIdAsync(otp.TargetUserId.Value);
            if (user == null)
            {
                return ServiceResult<AuthResponseDto>.Failure("Пользователь не найден.", StatusCodes.Status404NotFound);
            }

            if (!string.IsNullOrEmpty(otp.TargetRole) && !string.Equals(user.Role.ToString(), otp.TargetRole, StringComparison.OrdinalIgnoreCase))
            {
                return ServiceResult<AuthResponseDto>.Failure("Роль аккаунта изменилась. Выполните вход заново.", StatusCodes.Status403Forbidden);
            }

            otp.IsUsed = true;
            user.IsEmailVerified = true;
            otpMutated = true;
            await _userRepository.SaveChangesAsync();

            return ServiceResult<AuthResponseDto>.Success(BuildAuthResponse(user));
        }, r => r.IsSuccess || otpMutated);
    }

    public async Task<ServiceResult<AuthResponseDto>> GetCurrentUserAsync(int currentUserId)
    {
        var user = await _userRepository.GetByIdAsync(currentUserId);
        if (user == null)
        {
            return ServiceResult<AuthResponseDto>.Failure("Пользователь не найден.", StatusCodes.Status404NotFound);
        }

        return ServiceResult<AuthResponseDto>.Success(BuildAuthResponse(user));
    }

    public async Task<ServiceResult<AuthResponseDto>> UpdateProfileAsync(int currentUserId, UpdateProfileDto dto)
    {
        var cleanName = (dto.Name ?? string.Empty).Trim();
        if (cleanName.Length < 2 || cleanName.Length > 100)
        {
            return ServiceResult<AuthResponseDto>.Failure("Имя должно содержать от 2 до 100 символов.", StatusCodes.Status400BadRequest);
        }

        var user = await _userRepository.GetByIdAsync(currentUserId);
        if (user == null)
        {
            return ServiceResult<AuthResponseDto>.Failure("Пользователь не найден.", StatusCodes.Status404NotFound);
        }

        if (!string.IsNullOrEmpty(dto.NewPassword))
        {
            if (string.IsNullOrEmpty(dto.CurrentPassword) || !BCrypt.Net.BCrypt.Verify(dto.CurrentPassword, user.PasswordHash))
            {
                return ServiceResult<AuthResponseDto>.Failure("Неверный текущий пароль.", StatusCodes.Status400BadRequest);
            }

            if (dto.NewPassword.Length < 6 || Encoding.UTF8.GetByteCount(dto.NewPassword) > 72)
            {
                return ServiceResult<AuthResponseDto>.Failure("Новый пароль должен быть от 6 символов (не более 72 байт).", StatusCodes.Status400BadRequest);
            }

            user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(dto.NewPassword);
        }

        user.Name = cleanName;

        if (user.Role == UserRole.Trainer)
        {
            var linked = await _trainerRepository.GetByUserIdAsync(user.Id);
            if (linked != null)
            {
                var trackedTrainer = await _trainerRepository.GetByIdTrackingAsync(linked.Id);
                if (trackedTrainer != null)
                {
                    trackedTrainer.Name = cleanName;
                }
            }
        }

        await _userRepository.SaveChangesAsync();

        return ServiceResult<AuthResponseDto>.Success(BuildAuthResponse(user));
    }

    private async Task<ServiceResult<OtpChallengeResponseDto>> IssueEmailLoginOtpAsync(User user)
    {
        var email = user.Email.Trim().ToLowerInvariant();
        var nowUtc = DateTime.UtcNow;
        var nowUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var plainCode = OtpCryptoHelper.GenerateCode();
        var salt = OtpCryptoHelper.GenerateSalt();
        var hash = OtpCryptoHelper.ComputeHash(_otpHmacKey, salt, plainCode);
        var challengeToken = OtpCryptoHelper.GenerateToken(24);
        var roleStr = user.Role.ToString();

        await _otpRepository.MarkPreviousUnusedByEmailAsUsedAsync(email, OtpPurpose.Login2Fa);
        await _otpRepository.AddAsync(new PhoneOtp
        {
            TargetEmail = email,
            Channel = "Email",
            Purpose = OtpPurpose.Login2Fa,
            CodeSalt = salt,
            CodeHash = hash,
            ChallengeToken = challengeToken,
            TargetUserId = user.Id,
            TargetRole = roleStr,
            ExpiresAt = nowUtc.AddSeconds(OtpExpirySeconds),
            ExpiresAtUnix = nowUnix + OtpExpirySeconds,
            FailedAttempts = 0,
            MaxAttempts = OtpMaxAttempts,
            IsUsed = false,
            CreatedAt = nowUtc,
            CreatedAtUnix = nowUnix
        });
        await _otpRepository.SaveChangesAsync();

        return await DispatchEmailOtpAsync(
            recipientEmail: email,
            recipientName: user.Name,
            plainCode: plainCode,
            challengeToken: challengeToken,
            purpose: OtpPurpose.Login2Fa,
            userId: user.Id,
            targetRole: roleStr);
    }

    private async Task<ServiceResult<OtpChallengeResponseDto>> DispatchEmailOtpAsync(
        string recipientEmail,
        string recipientName,
        string plainCode,
        string challengeToken,
        OtpPurpose purpose,
        int userId,
        string? targetRole)
    {
        var (subject, plainText, htmlBody) = BuildOtpEmailContent(recipientName, plainCode, purpose);

        try
        {
            await _otpDelivery.SendEmailOtpAsync(recipientEmail, recipientName, subject, plainText, htmlBody);
        }
        catch (Exception ex)
        {
            var failedOtp = await _otpRepository.GetByChallengeTokenForUpdateAsync(challengeToken);
            if (failedOtp != null && !failedOtp.IsUsed)
            {
                failedOtp.IsUsed = true;
                await _otpRepository.SaveChangesAsync();
            }

            var message = ex is InvalidOperationException
                ? ex.Message
                : "Не удалось отправить письмо с кодом на Email. Проверьте настройки почты.";
            return ServiceResult<OtpChallengeResponseDto>.Failure(message, StatusCodes.Status502BadGateway);
        }

        return ServiceResult<OtpChallengeResponseDto>.Success(new OtpChallengeResponseDto
        {
            RequiresTwoFactor = true,
            Channel = "Email",
            ChallengeToken = challengeToken,
            MaskedTarget = PhoneNumberHelper.MaskEmail(recipientEmail),
            Purpose = purpose.ToString(),
            Role = targetRole,
            UserId = userId,
            Name = recipientName,
            Email = recipientEmail,
            ExpiresInSeconds = OtpExpirySeconds,
            ResendCooldownSeconds = OtpResendCooldownSeconds,
            OtpDelivered = true
        });
    }

    private async Task<ServiceResult<OtpChallengeResponseDto>> CheckEmailCooldownAsync(string normalizedEmail, OtpPurpose purpose, long nowUnix)
    {
        var latest = await _otpRepository.GetLatestByEmailAsync(normalizedEmail, purpose);
        if (latest != null && !latest.IsUsed && !IsOtpExpired(latest))
        {
            var createdUnix = GetCreatedUnix(latest);
            var elapsed = nowUnix - createdUnix;
            if (elapsed >= 0 && elapsed < OtpResendCooldownSeconds)
            {
                var waitSec = Math.Clamp((int)(OtpResendCooldownSeconds - elapsed), 1, OtpResendCooldownSeconds);
                return ServiceResult<OtpChallengeResponseDto>.Failure(
                    $"Повторная отправка кода на Email возможна через {waitSec} сек.",
                    StatusCodes.Status429TooManyRequests,
                    new Dictionary<string, string[]> { ["retryAfterSeconds"] = new[] { waitSec.ToString() } });
            }
        }

        return ServiceResult<OtpChallengeResponseDto>.Success(new OtpChallengeResponseDto());
    }

    private static (string Subject, string PlainText, string HtmlBody) BuildOtpEmailContent(string recipientName, string code, OtpPurpose purpose)
    {
        var cleanName = string.IsNullOrWhiteSpace(recipientName) ? "атлет" : recipientName.Trim();
        var encodedName = WebUtility.HtmlEncode(cleanName);
        var encodedCode = WebUtility.HtmlEncode(code);

        if (purpose == OtpPurpose.Register)
        {
            var subject = $"APEX GYM: код подтверждения регистрации — {code}";
            var plain = $"Здравствуйте, {cleanName}!\n\nВаш код подтверждения регистрации в APEX GYM: {code}\nКод действует 5 минут. После ввода кода выберите вашу роль (Атлет или Тренер).\n\nЕсли вы не регистрировались в APEX GYM, просто проигнорируйте это письмо.";
            var html = $"""
                <div style="font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto, sans-serif; background:#0b0e12; color:#f3f4f6; padding:28px; border-radius:14px; max-width:480px; margin:0 auto;">
                  <div style="font-size:13px; letter-spacing:2px; color:#ccff00; font-weight:800; margin-bottom:10px;">APEX // GYM</div>
                  <h2 style="margin:0 0 12px 0; font-size:20px; color:#ffffff;">Подтверждение регистрации</h2>
                  <p style="margin:0 0 18px 0; font-size:14px; line-height:1.5; color:#cbd5e1;">Здравствуйте, <strong>{encodedName}</strong>! Введите этот 6-значный код на сайте, чтобы подтвердить Email и выбрать роль (Атлет или Тренер):</p>
                  <div style="background:#141923; border:1px solid rgba(204,255,0,0.45); border-radius:10px; padding:16px; text-align:center; margin-bottom:18px;">
                    <span style="font-family: monospace; font-size:32px; font-weight:800; letter-spacing:8px; color:#ccff00;">{encodedCode}</span>
                  </div>
                  <p style="margin:0; font-size:12px; color:#94a3b8;">Код действует 5 минут. Никому не сообщайте этот код.</p>
                </div>
                """;
            return (subject, plain, html);
        }

        var loginSubject = $"APEX GYM: код для входа — {code}";
        var loginPlain = $"Здравствуйте, {cleanName}!\n\nВаш 6-значный код для входа в APEX GYM: {code}\nКод действует 5 минут. Никому не сообщайте этот код.";
        var loginHtml = $"""
            <div style="font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto, sans-serif; background:#0b0e12; color:#f3f4f6; padding:28px; border-radius:14px; max-width:480px; margin:0 auto;">
              <div style="font-size:13px; letter-spacing:2px; color:#00f0ff; font-weight:800; margin-bottom:10px;">APEX // GYM</div>
              <h2 style="margin:0 0 12px 0; font-size:20px; color:#ffffff;">Код подтверждения входа</h2>
              <p style="margin:0 0 18px 0; font-size:14px; line-height:1.5; color:#cbd5e1;">Здравствуйте, <strong>{encodedName}</strong>! Используйте этот код для завершения входа в аккаунт:</p>
              <div style="background:#141923; border:1px solid rgba(0,240,255,0.45); border-radius:10px; padding:16px; text-align:center; margin-bottom:18px;">
                <span style="font-family: monospace; font-size:32px; font-weight:800; letter-spacing:8px; color:#00f0ff;">{encodedCode}</span>
              </div>
              <p style="margin:0; font-size:12px; color:#94a3b8;">Код действует 5 минут. Если это были не вы — срочно смените пароль.</p>
            </div>
            """;
        return (loginSubject, loginPlain, loginHtml);
    }

    private AuthResponseDto BuildAuthResponse(User user) => new()
    {
        Token = _jwtService.GenerateToken(user),
        UserId = user.Id,
        Name = user.Name,
        Email = user.Email,
        PhoneNumber = user.PhoneNumber,
        IsPhoneVerified = user.IsPhoneVerified,
        IsEmailVerified = user.IsEmailVerified,
        IsRegistrationCompleted = user.IsRegistrationCompleted,
        TwoFactorEnabled = user.TwoFactorEnabled,
        Role = user.Role.ToString(),
        Balance = user.Balance,
        TrainerApprovalStatus = user.TrainerApprovalStatus,
        RequestedSpecialization = user.RequestedSpecialization,
        RequestedExperienceYears = user.RequestedExperienceYears
    };

    private static DateTime EnsureUtc(DateTime dt) => dt.Kind switch
    {
        DateTimeKind.Utc => dt,
        DateTimeKind.Local => dt.ToUniversalTime(),
        _ => DateTime.SpecifyKind(dt, DateTimeKind.Utc)
    };

    private static long GetCreatedUnix(PhoneOtp otp) =>
        otp.CreatedAtUnix > 0
            ? otp.CreatedAtUnix
            : new DateTimeOffset(EnsureUtc(otp.CreatedAt)).ToUnixTimeSeconds();

    private static bool IsOtpExpired(PhoneOtp otp)
    {
        var nowUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var expUnix = otp.ExpiresAtUnix > 0
            ? otp.ExpiresAtUnix
            : new DateTimeOffset(EnsureUtc(otp.ExpiresAt)).ToUnixTimeSeconds();
        return expUnix <= nowUnix;
    }

    private static string FormatRoleRu(UserRole role) => role switch
    {
        UserRole.Admin => "Админ",
        UserRole.Trainer => "Тренер",
        _ => "Атлет"
    };
}
