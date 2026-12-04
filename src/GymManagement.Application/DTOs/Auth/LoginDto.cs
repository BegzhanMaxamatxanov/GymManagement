using GymManagementApi.Models;

namespace GymManagementApi.DTOs;

public class LoginDto
{
    public string Email { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public UserRole? ExpectedRole { get; set; }
}
