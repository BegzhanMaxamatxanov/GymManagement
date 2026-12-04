namespace GymManagementApi.Models;

public class CheckIn
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public User? User { get; set; }
    public DateTime CheckInTime { get; set; } = DateTime.UtcNow;
    public CheckInStatus Status { get; set; } = CheckInStatus.Granted;
    public string Notes { get; set; } = string.Empty;
}
