namespace GymManagementApi.Models;

public class User
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }
    public bool IsPhoneVerified { get; set; } = false;
    public bool IsEmailVerified { get; set; } = false;
    public bool IsRegistrationCompleted { get; set; } = true;
    public string? RegistrationToken { get; set; }
    public long RegistrationTokenExpiresAtUnix { get; set; } = 0;
    public string TrainerApprovalStatus { get; set; } = "None";
    public string? RequestedSpecialization { get; set; }
    public int RequestedExperienceYears { get; set; } = 0;
    public string? RequestedBio { get; set; }
    public DateTime? TrainerRequestedAt { get; set; }
    public bool TwoFactorEnabled { get; set; } = true;
    public string PasswordHash { get; set; } = string.Empty;
    public UserRole Role { get; set; } = UserRole.User;
    public decimal Balance { get; set; } = 150.0m;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public List<Membership> Memberships { get; set; } = new();
    public List<CheckIn> CheckIns { get; set; } = new();
    public List<WalletTransaction> WalletTransactions { get; set; } = new();
    public List<SessionBooking> SessionBookings { get; set; } = new();
}
