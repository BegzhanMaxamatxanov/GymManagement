namespace GymManagementApi.DTOs;

public class CreateBookingDto
{
    public int? UserId { get; set; }
    public int TrainerId { get; set; }
    public string SessionDate { get; set; } = string.Empty;
    public string TimeSlot { get; set; } = string.Empty;
    public string? SessionType { get; set; } = "1on1";
    public string? Notes { get; set; }
}
