using GymManagementApi.Models;

namespace GymManagementApi.DTOs;

public class CompleteRegisterDto
{
    public string RegistrationToken { get; set; } = string.Empty;
    public UserRole Role { get; set; } = UserRole.User;
    public string Password { get; set; } = string.Empty;
    public string? InviteCode { get; set; }
    public string? Specialization { get; set; }
    public int ExperienceYears { get; set; } = 3;
    public string? Bio { get; set; }
    public string? ImageUrl { get; set; }
}
