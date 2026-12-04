namespace GymManagementApi.Models;

/// <summary>Links a workout plan to a client who should follow it.</summary>
public class WorkoutPlanAssignment
{
    public int WorkoutPlanId { get; set; }
    public WorkoutPlan? WorkoutPlan { get; set; }
    public int UserId { get; set; }
    public User? User { get; set; }
    public int? AssignedByUserId { get; set; }
    public DateTime AssignedAt { get; set; } = DateTime.UtcNow;
}
