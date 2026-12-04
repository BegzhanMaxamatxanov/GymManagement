using FluentValidation;
using GymManagementApi.DTOs;
using GymManagementApi.Models;
using GymManagementApi.Repositories.Interfaces;
using GymManagementApi.Services;
using GymManagementApi.Services.Interfaces;
using Microsoft.AspNetCore.Http;

namespace GymManagementApi.Services.Implementations;

public class RegistrationService : IRegistrationService
{
    private const int RegistrationSessionMinutes = 30;
    private const string AlreadyRegistered = "Пользователь с таким email уже существует.";

    private const string UnknownSpecialization = "Выберите специализацию из списка.";
    private readonly IUserRepository _users;
    private readonly ITrainerRepository _trainers;
    private readonly IStaffInviteRepository _invites;
    private readonly ISpecializationService _specializations;
    private readonly IOtpService _otp;
    private readonly IEmailSender _email;
    private readonly IEmailVerificationService _emailVerifier;
    private readonly IJwtService _jwt;
    private readonly IAuditService _audit;
    private readonly IClubClock _clock;
    private readonly IValidator<StartRegisterDto> _startValidator;
    private readonly IValidator<VerifyRegisterEmailDto> _verifyValidator;
    private readonly IValidator<CompleteRegisterDto> _completeValidator;
    private readonly IValidator<CreateStaffAccountDto> _staffValidator;

    public RegistrationService(
        IUserRepository users, ITrainerRepository trainers, IStaffInviteRepository invites,
        ISpecializationService specializations, IOtpService otp,
        IEmailSender email, IEmailVerificationService emailVerifier, IJwtService jwt, IAuditService audit,
        IClubClock clock, IValidator<StartRegisterDto> startValidator,
        IValidator<VerifyRegisterEmailDto> verifyValidator, IValidator<CompleteRegisterDto> completeValidator,
        IValidator<CreateStaffAccountDto> staffValidator)
    {
        _users = users;
        _trainers = trainers;
        _invites = invites;
        _specializations = specializations;
        _otp = otp;
        _email = email;
        _emailVerifier = emailVerifier;
        _jwt = jwt;
        _audit = audit;
        _clock = clock;
        _startValidator = startValidator;
        _verifyValidator = verifyValidator;
        _completeValidator = completeValidator;
        _staffValidator = staffValidator;
    }

    /// <summary>
    /// Answers identically for new and already registered addresses, so the endpoint cannot be used
    /// to discover accounts. The owner of an existing account receives a notice instead of a code.
    /// </summary>
    public async Task<ServiceResult<OtpChallengeResponseDto>> StartAsync(StartRegisterDto dto)
    {
        if (await _startValidator.CheckAsync<StartRegisterDto, OtpChallengeResponseDto>(dto) is { } invalid) return invalid;

        var email = dto.Email.Trim().ToLowerInvariant();
        var name = dto.Name.Trim();

        var deliverable = await _emailVerifier.VerifyDeliverableAsync(email);
        if (!deliverable.IsValid)
        {
            var message = deliverable.ErrorMessage ?? "Укажите реальный Email адрес.";
            return ServiceResult<OtpChallengeResponseDto>.Failure(message, StatusCodes.Status400BadRequest,
                new Dictionary<string, string[]> { ["email"] = new[] { message } });
        }

        var exists = false;
        var prepared = await _users.ExecuteInTransactionAsync(async () =>
        {
            await _users.DeleteStalePendingUsersAsync(_clock.UtcNow.AddHours(-24));
            await _users.SaveChangesAsync();

            var throttle = await _otp.CheckThrottleAsync(email, OtpPurpose.Register);
            if (!throttle.IsSuccess) return throttle.As<IssuedOtp>();

            var user = await _users.GetByEmailForUpdateAsync(email);
            exists = user is { IsRegistrationCompleted: true };
            if (user == null)
            {
                user = new User
                {
                    Name = name,
                    Email = email,
                    IsRegistrationCompleted = false,
                    CreatedAt = _clock.UtcNow
                };
                await _users.AddAsync(user);
                await _users.SaveChangesAsync();
            }
            else if (!exists)
            {
                user.Name = name;
                user.IsEmailVerified = false;
                user.RegistrationToken = null;
                user.RegistrationTokenExpiresAt = null;
            }

            var issued = await _otp.StageAsync(email, OtpPurpose.Register, user);
            await _users.SaveChangesAsync();
            return ServiceResult<IssuedOtp>.Success(issued);
        }, r => r.IsSuccess);

        if (!prepared.IsSuccess) return prepared.As<OtpChallengeResponseDto>();

        var issuedOtp = prepared.Data!;
        var mail = exists
            ? EmailTemplates.Notice(email, name, "аккаунт уже существует",
                "Кто-то пытался зарегистрироваться с вашим адресом. Если это были вы, войдите или восстановите пароль.")
            : EmailTemplates.Code(email, name, "подтверждение регистрации",
                "Введите этот код на сайте, чтобы подтвердить Email.", issuedOtp.Code);

        try
        {
            await _email.SendAsync(mail);
        }
        catch (InvalidOperationException ex)
        {
            await _users.ExecuteInTransactionAsync(async () =>
            {
                await _otp.RevokeAsync(issuedOtp.ChallengeToken);
                return true;
            });
            return ServiceResult<OtpChallengeResponseDto>.Failure(ex.Message, StatusCodes.Status502BadGateway);
        }

        return ServiceResult<OtpChallengeResponseDto>.Success(new OtpChallengeResponseDto
        {
            ChallengeToken = issuedOtp.ChallengeToken,
            Email = email,
            Name = name,
            MaskedTarget = PhoneNumberHelper.MaskEmail(email),
            ExpiresInSeconds = OtpCryptoHelper.OtpExpirySeconds,
            ResendCooldownSeconds = OtpCryptoHelper.OtpResendCooldownSeconds
        });
    }

    public async Task<ServiceResult<VerifyRegisterEmailResponseDto>> VerifyEmailAsync(VerifyRegisterEmailDto dto)
    {
        if (await _verifyValidator.CheckAsync<VerifyRegisterEmailDto, VerifyRegisterEmailResponseDto>(dto) is { } invalid) return invalid;

        var mutated = false;
        return await _users.ExecuteInTransactionAsync(async () =>
        {
            var check = await _otp.ConsumeAsync(dto.ChallengeToken, OtpPurpose.Register, dto.Code);
            mutated = check.Mutated;
            if (check.Otp == null) return ServiceResult<VerifyRegisterEmailResponseDto>.Failure(check.Error!);

            var user = check.Otp.TargetUserId is { } id ? await _users.GetByIdForUpdateAsync(id) : null;
            if (user == null || user.IsRegistrationCompleted)
            {
                return ServiceResult<VerifyRegisterEmailResponseDto>.Failure("Сессия регистрации недействительна. Войдите в систему.");
            }

            user.IsEmailVerified = true;
            user.RegistrationToken = OtpCryptoHelper.GenerateToken();
            user.RegistrationTokenExpiresAt = _clock.UtcNow.AddMinutes(RegistrationSessionMinutes);
            await _users.SaveChangesAsync();

            return ServiceResult<VerifyRegisterEmailResponseDto>.Success(new VerifyRegisterEmailResponseDto
            {
                RegistrationToken = user.RegistrationToken,
                UserId = user.Id,
                Name = user.Name,
                Email = user.Email
            });
        }, r => r.IsSuccess || mutated);
    }

    public async Task<ServiceResult<AuthResponseDto>> CompleteAsync(CompleteRegisterDto dto)
    {
        if (await _completeValidator.CheckAsync<CompleteRegisterDto, AuthResponseDto>(dto) is { } invalid) return invalid;

        string? specialization = null;
        if (dto.Role == UserRole.Trainer)
        {
            specialization = await _specializations.ResolveAsync(dto.Specialization);
            if (specialization == null) return ServiceResult<AuthResponseDto>.Failure(UnknownSpecialization);
        }
        if (!MediaUrlValidator.IsSafeImageUrl(dto.ImageUrl))
        {
            return ServiceResult<AuthResponseDto>.Failure("Некорректная или небезопасная ссылка на изображение.");
        }

        string? phone = null;
        if (PhoneNumberHelper.TryNormalize(dto.PhoneNumber, out var normalized)) phone = normalized;
        var inviteCode = dto.InviteCode?.Trim();

        return await _users.ExecuteInTransactionAsync(async () =>
        {
            var user = await _users.GetByRegistrationTokenForUpdateAsync(dto.RegistrationToken.Trim());
            if (user == null || user.IsRegistrationCompleted || !user.IsEmailVerified
                || user.RegistrationTokenExpiresAt <= _clock.UtcNow)
            {
                return ServiceResult<AuthResponseDto>.Failure("Сессия регистрации истекла. Подтвердите Email заново.");
            }

            if (phone != null && await _users.PhoneExistsAsync(phone, user.Id))
            {
                return ServiceResult<AuthResponseDto>.Conflict("Этот номер телефона уже привязан к другому аккаунту.");
            }

            StaffInvite? invite = null;
            if (dto.Role == UserRole.Trainer && !string.IsNullOrEmpty(inviteCode))
            {
                invite = await _invites.GetByCodeForUpdateAsync(inviteCode);
                if (invite == null || invite.Role != UserRole.Trainer || !invite.IsActive
                    || invite.UsedCount >= invite.MaxUses || invite.ExpiresAt <= _clock.UtcNow)
                {
                    return ServiceResult<AuthResponseDto>.Forbidden(
                        "Инвайт-код недействителен. Оставьте поле пустым, чтобы отправить заявку администратору.");
                }
            }

            user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(dto.Password);
            user.PhoneNumber = phone;
            user.TwoFactorEnabled = true;
            user.IsRegistrationCompleted = true;
            user.AcceptedTermsAt = _clock.UtcNow;
            user.RegistrationToken = null;
            user.RegistrationTokenExpiresAt = null;

            if (dto.Role == UserRole.Trainer)
            {
                user.RequestedSpecialization = specialization;
                user.RequestedExperienceYears = dto.ExperienceYears!.Value;
                user.RequestedBio = dto.Bio?.Trim();
                user.TrainerRequestedAt = _clock.UtcNow;
                user.TrainerApprovalStatus = invite == null ? TrainerApprovalStatus.Pending : TrainerApprovalStatus.Approved;
            }

            if (invite != null)
            {
                user.Role = UserRole.Trainer;
                invite.UsedCount++;
                invite.UsedByEmail = user.Email;
                invite.UsedAt = _clock.UtcNow;
                invite.IsActive = invite.UsedCount < invite.MaxUses;
                await TrainerCards.EnsureAsync(_trainers, user, specialization, user.RequestedExperienceYears, dto.Bio, dto.ImageUrl);
                await _audit.StageAsync(user.Id, "invite.used", "StaffInvite", invite.Id, user.Email);
            }

            await _users.SaveChangesAsync();
            var response = new AuthResponseDto().FillAuth(user);
            response.Token = _jwt.GenerateToken(user);
            return ServiceResult<AuthResponseDto>.Success(response);
        }, r => r.IsSuccess);
    }

    public async Task<ServiceResult<UserSummaryDto>> CreateStaffAsync(CreateStaffAccountDto dto, int actorUserId)
    {
        if (await _staffValidator.CheckAsync<CreateStaffAccountDto, UserSummaryDto>(dto) is { } invalid) return invalid;

        string? staffSpecialization = null;
        if (dto.Role == UserRole.Trainer && !string.IsNullOrWhiteSpace(dto.Specialization))
        {
            staffSpecialization = await _specializations.ResolveAsync(dto.Specialization);
            if (staffSpecialization == null) return ServiceResult<UserSummaryDto>.Failure(UnknownSpecialization);
        }
        if (!MediaUrlValidator.IsSafeImageUrl(dto.ImageUrl))
        {
            return ServiceResult<UserSummaryDto>.Failure("Некорректная или небезопасная ссылка на изображение.");
        }

        string? phone = null;
        if (PhoneNumberHelper.TryNormalize(dto.PhoneNumber, out var normalized)) phone = normalized;
        var email = dto.Email.Trim().ToLowerInvariant();

        return await _users.ExecuteInTransactionAsync(async () =>
        {
            var user = await _users.GetByEmailForUpdateAsync(email);
            if (user is { IsRegistrationCompleted: true }) return ServiceResult<UserSummaryDto>.Conflict(AlreadyRegistered);
            if (phone != null && await _users.PhoneExistsAsync(phone, user?.Id))
            {
                return ServiceResult<UserSummaryDto>.Conflict("Этот номер телефона уже привязан к другому аккаунту.");
            }

            if (user == null)
            {
                user = new User { Email = email, CreatedAt = _clock.UtcNow };
                await _users.AddAsync(user);
            }

            user.Name = dto.Name.Trim();
            user.PhoneNumber = phone;
            user.IsEmailVerified = true;
            user.IsRegistrationCompleted = true;
            user.RegistrationToken = null;
            user.RegistrationTokenExpiresAt = null;
            user.TwoFactorEnabled = true;
            user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(dto.Password);
            user.Role = dto.Role;
            user.RevokeTokens();
            await _users.SaveChangesAsync();

            if (dto.Role == UserRole.Trainer)
            {
                user.TrainerApprovalStatus = TrainerApprovalStatus.Approved;
                await TrainerCards.EnsureAsync(_trainers, user, staffSpecialization, dto.ExperienceYears, dto.Bio, dto.ImageUrl);
            }

            await _audit.StageAsync(actorUserId, "staff.created", "User", user.Id, $"{user.Email} ({user.Role})");
            await _users.SaveChangesAsync();
            return ServiceResult<UserSummaryDto>.Success(user.ToSummary(), StatusCodes.Status201Created);
        }, r => r.IsSuccess);
    }
}
