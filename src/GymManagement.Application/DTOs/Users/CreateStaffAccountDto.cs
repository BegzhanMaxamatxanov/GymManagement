using GymManagementApi.Models;

namespace GymManagementApi.DTOs;

public class CreateStaffAccountDto
{
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }
    public string Password { get; set; } = string.Empty;
    public UserRole Role { get; set; } = UserRole.Trainer;
    public string? Specialization { get; set; }
    public int ExperienceYears { get; set; } = 3;
    public string? Bio { get; set; }
    public string? ImageUrl { get; set; }
}
