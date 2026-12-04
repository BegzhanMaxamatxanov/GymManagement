namespace GymManagementApi.Models;

public class Membership
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public MembershipType Type { get; set; }
    public MembershipStatus Status { get; set; }
    public DateTime? FrozenAt { get; set; }
    public int FreezeCount { get; set; } = 0;

    public User? User { get; set; }
}
