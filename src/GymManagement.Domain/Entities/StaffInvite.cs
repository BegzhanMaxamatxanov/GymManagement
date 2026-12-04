namespace GymManagementApi.Models;

public class StaffInvite
{
    public int Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public UserRole Role { get; set; } = UserRole.Trainer;
    public string Note { get; set; } = string.Empty;
    public int MaxUses { get; set; } = 1;
    public int UsedCount { get; set; } = 0;
    public bool IsActive { get; set; } = true;
    public int? CreatedByUserId { get; set; }
    public string? CreatedByName { get; set; }
    public string? UsedByEmail { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ExpiresAt { get; set; }
    public DateTime? UsedAt { get; set; }
}
