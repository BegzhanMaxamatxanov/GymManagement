namespace GymManagementApi.DTOs;

public class UserSummaryDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }
    public bool IsPhoneVerified { get; set; }
    public bool IsEmailVerified { get; set; }
    public bool IsRegistrationCompleted { get; set; } = true;
    public bool TwoFactorEnabled { get; set; }
    public bool IsBlocked { get; set; }
    public string Role { get; set; } = string.Empty;
    public decimal Balance { get; set; }
    public DateTime CreatedAt { get; set; }
    public string? ActiveMembershipType { get; set; }
    public string? ActiveMembershipStatus { get; set; }
    public int BookingsCount { get; set; }
    public string TrainerApprovalStatus { get; set; } = "None";
    public string? RequestedSpecialization { get; set; }
    public int RequestedExperienceYears { get; set; }
    public string? RequestedBio { get; set; }
    public DateTime? TrainerRequestedAt { get; set; }
}
