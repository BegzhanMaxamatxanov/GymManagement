namespace GymManagementApi.Models;

public class PhoneOtp
{
    public int Id { get; set; }
    public string TargetEmail { get; set; } = string.Empty;
    public string Channel { get; set; } = "Email";
    public OtpPurpose Purpose { get; set; } = OtpPurpose.Register;
    public string CodeSalt { get; set; } = string.Empty;
    public string CodeHash { get; set; } = string.Empty;
    public string ChallengeToken { get; set; } = string.Empty;
    public int? TargetUserId { get; set; }
    public string? TargetRole { get; set; }
    public DateTime ExpiresAt { get; set; }
    public long ExpiresAtUnix { get; set; }
    public int FailedAttempts { get; set; } = 0;
    public int MaxAttempts { get; set; } = 5;
    public bool IsUsed { get; set; } = false;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public long CreatedAtUnix { get; set; }
}
