namespace GymManagementApi.DTOs;

public class UpdateTrainerProfileDto
{
    public string Specialization { get; set; } = string.Empty;
    public int ExperienceYears { get; set; }
    public string? ImageUrl { get; set; }
    public string? Bio { get; set; }
}
