namespace GymManagementApi.Models;

public class Trainer
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Specialization { get; set; } = string.Empty;
    public int ExperienceYears { get; set; }
    public string ImageUrl { get; set; } = string.Empty;
    public string Bio { get; set; } = string.Empty;
    public int? UserId { get; set; }

    /// <summary>Archived coaches are hidden and cannot be booked, but their history remains.</summary>
    public bool IsArchived { get; set; }

    public List<WorkoutPlan> WorkoutPlans { get; set; } = new();
    public List<SessionBooking> SessionBookings { get; set; } = new();
}
