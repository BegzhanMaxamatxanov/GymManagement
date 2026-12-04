using GymManagementApi.Models;

namespace GymManagementApi.DTOs;

public class AuthResponseDto
{
    public string Token { get; set; } = string.Empty;
    public int UserId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }
    public bool IsPhoneVerified { get; set; }
    public bool IsEmailVerified { get; set; }
    public bool IsRegistrationCompleted { get; set; } = true;
    public bool TwoFactorEnabled { get; set; }
    public string Role { get; set; } = string.Empty;
    public decimal Balance { get; set; }
    public string TrainerApprovalStatus { get; set; } = "None";
    public string? RequestedSpecialization { get; set; }
    public int RequestedExperienceYears { get; set; }
}

/// <summary>Login answer: either a second-factor challenge, or the session itself when 2FA is off.</summary>
public class OtpChallengeResponseDto : AuthResponseDto
{
    public bool RequiresTwoFactor { get; set; } = true;
    public string ChallengeToken { get; set; } = string.Empty;
    public string MaskedTarget { get; set; } = string.Empty;
    public int ExpiresInSeconds { get; set; }
    public int ResendCooldownSeconds { get; set; }
}

public class StartRegisterDto
{
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
}

public class VerifyRegisterEmailDto
{
    public string ChallengeToken { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
}

public class VerifyRegisterEmailResponseDto
{
    public bool Verified { get; set; } = true;
    public string RegistrationToken { get; set; } = string.Empty;
    public int UserId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
}

public class CompleteRegisterDto
{
    public string RegistrationToken { get; set; } = string.Empty;
    public UserRole Role { get; set; } = UserRole.User;
    public string Password { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }

    /// <summary>The applicant accepted the terms and data processing, and confirms being 16 or older.</summary>
    public bool AcceptTerms { get; set; }

    public string? InviteCode { get; set; }
    public string? Specialization { get; set; }

    /// <summary>Required for coach applicants.</summary>
    public int? ExperienceYears { get; set; }

    public string? Bio { get; set; }
    public string? ImageUrl { get; set; }
}

public class LoginDto
{
    public string Email { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public UserRole? ExpectedRole { get; set; }
}

public class ResendLoginOtpDto
{
    public string ChallengeToken { get; set; } = string.Empty;
}

public class VerifyLoginOtpDto
{
    public string ChallengeToken { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
}

public class UpdateProfileDto
{
    public string Name { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }
    public bool? TwoFactorEnabled { get; set; }
    public string? CurrentPassword { get; set; }
    public string? NewPassword { get; set; }
}

public class ForgotPasswordDto
{
    public string Email { get; set; } = string.Empty;
}

public record ChallengeDto(string ChallengeToken, int ExpiresInSeconds, int ResendCooldownSeconds);

public class ResetPasswordDto
{
    public string ChallengeToken { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string NewPassword { get; set; } = string.Empty;
}

public class RequestEmailChangeDto
{
    public string NewEmail { get; set; } = string.Empty;
    public string CurrentPassword { get; set; } = string.Empty;
}

public class ConfirmEmailChangeDto
{
    public string ChallengeToken { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
}

public class DeleteAccountDto
{
    public string CurrentPassword { get; set; } = string.Empty;
}
