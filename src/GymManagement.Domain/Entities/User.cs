namespace GymManagementApi.Models;

public class User
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }
    public bool IsPhoneVerified { get; set; }
    public bool IsEmailVerified { get; set; }
    public bool IsRegistrationCompleted { get; set; } = true;
    public string? RegistrationToken { get; set; }
    public DateTime? RegistrationTokenExpiresAt { get; set; }
    public TrainerApprovalStatus TrainerApprovalStatus { get; set; } = TrainerApprovalStatus.None;
    public string? RequestedSpecialization { get; set; }
    public int RequestedExperienceYears { get; set; }
    public string? RequestedBio { get; set; }
    public DateTime? TrainerRequestedAt { get; set; }
    public bool TwoFactorEnabled { get; set; } = true;
    public string PasswordHash { get; set; } = string.Empty;
    public UserRole Role { get; set; } = UserRole.User;
    public decimal Balance { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>Embedded in access tokens; rotating it revokes every token issued earlier.</summary>
    public string SecurityStamp { get; set; } = NewSecurityStamp();

    public bool IsBlocked { get; set; }

    /// <summary>Set when the account was deleted: personal data is erased, history is kept.</summary>
    public DateTime? DeletedAt { get; set; }

    public int FailedLoginCount { get; set; }
    public DateTime? LockoutEndsAt { get; set; }
    public DateTime? AcceptedTermsAt { get; set; }

    /// <summary>Short-lived code a client shows at reception to pass the turnstile.</summary>
    public string? GatePassCode { get; set; }

    public DateTime? GatePassExpiresAt { get; set; }

    public List<Membership> Memberships { get; set; } = new();
    public List<CheckIn> CheckIns { get; set; } = new();
    public List<WalletTransaction> WalletTransactions { get; set; } = new();
    public List<SessionBooking> SessionBookings { get; set; } = new();

    /// <summary>Generates a new random security stamp.</summary>
    public static string NewSecurityStamp() => Guid.NewGuid().ToString("N");

    /// <summary>Invalidates all previously issued access tokens.</summary>
    public void RevokeTokens() => SecurityStamp = NewSecurityStamp();
}
