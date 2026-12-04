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
    public string SessionDate { get; set; } = string.Empty;
    public string TimeSlot { get; set; } = string.Empty;
    public string SessionType { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string Notes { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
}
