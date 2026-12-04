namespace GymManagementApi.DTOs;

public class RescheduleBookingDto
{
    public string SessionDate { get; set; } = string.Empty;
    public string TimeSlot { get; set; } = string.Empty;
    public string? Notes { get; set; }
}
