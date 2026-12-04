namespace GymManagementApi.Models;

/// <summary>A client's best weight for a lift.</summary>
public class PersonalRecord
{
    public int UserId { get; set; }
    public User? User { get; set; }
    public string Lift { get; set; } = string.Empty;
    public decimal WeightKg { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
