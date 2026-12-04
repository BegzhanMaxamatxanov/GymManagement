namespace GymManagementApi.DTOs;

public class StaffInviteDto
{
    public int Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
    public string Note { get; set; } = string.Empty;
    public int MaxUses { get; set; }
    public int UsedCount { get; set; }
    public bool IsActive { get; set; }
    public string? CreatedByName { get; set; }
    public string? UsedByEmail { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ExpiresAt { get; set; }
    public DateTime? UsedAt { get; set; }
}
