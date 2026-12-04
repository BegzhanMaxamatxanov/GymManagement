namespace GymManagementApi.DTOs;

public class CheckInDto
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public string UserName { get; set; } = string.Empty;
    public string UserEmail { get; set; } = string.Empty;
    public DateTime CheckInTime { get; set; }
    public string Status { get; set; } = string.Empty;
    public string Notes { get; set; } = string.Empty;
}

/// <summary>Reception check-in: identify the client by gate pass code or by id.</summary>
public class CreateCheckInDto
{
    public int? UserId { get; set; }
    public string? PassCode { get; set; }
    public string? Gate { get; set; }
}
