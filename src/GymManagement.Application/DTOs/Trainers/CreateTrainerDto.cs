namespace GymManagementApi.DTOs;

public class CreateTrainerDto
{
    public string Name { get; set; } = string.Empty;
    public string Specialization { get; set; } = string.Empty;
    public int ExperienceYears { get; set; }
    public string? ImageUrl { get; set; }
    public string? Bio { get; set; }
    public int? UserId { get; set; }
}
