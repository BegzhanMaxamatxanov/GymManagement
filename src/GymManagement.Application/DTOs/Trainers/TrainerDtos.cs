namespace GymManagementApi.DTOs;

public class TrainerDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Specialization { get; set; } = string.Empty;
    public int ExperienceYears { get; set; }
    public string ImageUrl { get; set; } = string.Empty;
    public string Bio { get; set; } = string.Empty;
    public int CompletedSessions { get; set; }
    public bool IsArchived { get; set; }

    /// <summary>Linked account; visible to administrators and to the owner only.</summary>
    public int? UserId { get; set; }
}

public class CreateTrainerDto
{
    public string Name { get; set; } = string.Empty;
    public string Specialization { get; set; } = string.Empty;
    public int ExperienceYears { get; set; }
    public string? ImageUrl { get; set; }
    public string? Bio { get; set; }
    public int? UserId { get; set; }
}

public class UpdateTrainerDto : CreateTrainerDto
{
}

public class UpdateTrainerProfileDto
{
    public string Specialization { get; set; } = string.Empty;
    public int ExperienceYears { get; set; }
    public string? ImageUrl { get; set; }
    public string? Bio { get; set; }
}
