namespace GymManagementApi.Models;

public class SessionBooking
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public User? User { get; set; }

    public int TrainerId { get; set; }
    public Trainer? Trainer { get; set; }

    /// <summary>Calendar date in the club's time zone.</summary>
    public DateOnly SessionDate { get; set; }

    /// <summary>Start time in the club's time zone.</summary>
    public TimeOnly TimeSlot { get; set; }

    public string SessionType { get; set; } = "1on1";
    public BookingStatus Status { get; set; } = BookingStatus.Pending;
    public string Notes { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
