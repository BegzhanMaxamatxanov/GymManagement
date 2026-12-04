using GymManagementApi.Models;

namespace GymManagementApi.DTOs;

public class CreateStaffInviteDto
{
    public UserRole Role { get; set; } = UserRole.Trainer;
    public string? Note { get; set; }
    public int MaxUses { get; set; } = 1;
    public int? ExpiresInDays { get; set; }
}
