using GymManagementApi.Models;

namespace GymManagementApi.DTOs;

public class BookingDto
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public string UserName { get; set; } = string.Empty;
    public string UserEmail { get; set; } = string.Empty;
    public int TrainerId { get; set; }
    public string TrainerName { get; set; } = string.Empty;
    public string TrainerSpecialization { get; set; } = string.Empty;

    /// <summary>Club-local date, yyyy-MM-dd.</summary>
    public string SessionDate { get; set; } = string.Empty;

    /// <summary>Club-local start time, HH:mm.</summary>
    public string TimeSlot { get; set; } = string.Empty;

    public string SessionType { get; set; } = "1on1";
    public string Status { get; set; } = string.Empty;
    public string Notes { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public bool HasStarted { get; set; }

    /// <summary>A client may still cancel or move the session.</summary>
    public bool CanClientChange { get; set; }
}

public class CreateBookingDto
{
    public int? UserId { get; set; }
    public int TrainerId { get; set; }
    public string SessionDate { get; set; } = string.Empty;
    public string TimeSlot { get; set; } = string.Empty;
    public string? SessionType { get; set; } = "1on1";
    public string? Notes { get; set; }
}

public class RescheduleBookingDto
{
    public string SessionDate { get; set; } = string.Empty;
    public string TimeSlot { get; set; } = string.Empty;
    public string? Notes { get; set; }
}

public class UpdateBookingStatusDto
{
    public BookingStatus Status { get; set; }
    public string? Reason { get; set; }
}
