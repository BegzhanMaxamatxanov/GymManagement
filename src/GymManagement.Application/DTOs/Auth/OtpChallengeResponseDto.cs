namespace GymManagementApi.DTOs;

public class OtpChallengeResponseDto
{
    public bool RequiresTwoFactor { get; set; } = true;
    public string Channel { get; set; } = "Email";
    public string ChallengeToken { get; set; } = string.Empty;
    public string MaskedTarget { get; set; } = string.Empty;
    public string Purpose { get; set; } = string.Empty;
    public string? Role { get; set; }
    public int ExpiresInSeconds { get; set; } = 300;
    public int ResendCooldownSeconds { get; set; } = 30;
    public bool OtpDelivered { get; set; } = false;

    // Populated only when RequiresTwoFactor == false (e.g., seeded @gym.com presets)
    public string? Token { get; set; }
    public int? UserId { get; set; }
    public string? Name { get; set; }
    public string? Email { get; set; }
    public string? PhoneNumber { get; set; }
    public bool? IsPhoneVerified { get; set; }
    public bool? TwoFactorEnabled { get; set; }
    public decimal? Balance { get; set; }
    public string? TrainerApprovalStatus { get; set; }
    public string? RequestedSpecialization { get; set; }
    public int? RequestedExperienceYears { get; set; }
}
