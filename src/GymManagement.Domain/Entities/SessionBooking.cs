namespace GymManagementApi.Models;

public class SessionBooking
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public User? User { get; set; }

    public int TrainerId { get; set; }
    public Trainer? Trainer { get; set; }

    public string SessionDate { get; set; } = string.Empty; // "YYYY-MM-DD"
    public string TimeSlot { get; set; } = string.Empty;    // "09:00", "12:00", etc.
    public string SessionType { get; set; } = "1on1";
    public BookingStatus Status { get; set; } = BookingStatus.Pending;
    public string Notes { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
