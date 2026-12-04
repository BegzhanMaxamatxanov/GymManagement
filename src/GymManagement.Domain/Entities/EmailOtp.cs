namespace GymManagementApi.Models;

/// <summary>A hashed one-time code sent by e-mail.</summary>
public class EmailOtp
{
    public int Id { get; set; }
    public string TargetEmail { get; set; } = string.Empty;
    public OtpPurpose Purpose { get; set; } = OtpPurpose.Register;
    public string CodeSalt { get; set; } = string.Empty;
    public string CodeHash { get; set; } = string.Empty;
    public string ChallengeToken { get; set; } = string.Empty;
    public int? TargetUserId { get; set; }
    public UserRole? TargetRole { get; set; }
    public DateTime ExpiresAt { get; set; }
    public int FailedAttempts { get; set; }
    public int MaxAttempts { get; set; } = 5;
    public bool IsUsed { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
