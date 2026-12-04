namespace GymManagementApi.Models;

/// <summary>A workout day a client marked as completed.</summary>
public class WorkoutLog
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public User? User { get; set; }

    /// <summary>Calendar date in the club's time zone.</summary>
    public DateOnly Date { get; set; }

    public DateTime CompletedAt { get; set; } = DateTime.UtcNow;
}
