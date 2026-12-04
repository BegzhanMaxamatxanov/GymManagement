using GymManagementApi.Models;

namespace GymManagementApi.DTOs;

public class UpdateBookingStatusDto
{
    public BookingStatus Status { get; set; }
    public string? Reason { get; set; }
}
