namespace GymManagementApi.DTOs;

public class UpdateProfileDto
{
    public string Name { get; set; } = string.Empty;
    public string? CurrentPassword { get; set; }
    public string? NewPassword { get; set; }
}
