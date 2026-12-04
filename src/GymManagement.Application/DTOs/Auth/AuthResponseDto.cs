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
    public decimal Balance { get; set; } = 150.0m;
    public string TrainerApprovalStatus { get; set; } = "None";
    public string? RequestedSpecialization { get; set; }
    public int RequestedExperienceYears { get; set; } = 0;
}
