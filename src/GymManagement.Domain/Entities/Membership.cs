namespace GymManagementApi.Models;

public class Membership
{
    public int Id { get; set; }
    public int UserId { get; set; }

    /// <summary>A start date in the future means the pass is queued behind the current one.</summary>
    public DateTime StartDate { get; set; }

    public DateTime EndDate { get; set; }
    public MembershipType Type { get; set; }
    public MembershipStatus Status { get; set; }
    public DateTime? FrozenAt { get; set; }
    public int FreezeCount { get; set; }

    /// <summary>Total money paid for this pass; the basis for pro-rated refunds.</summary>
    public decimal PricePaid { get; set; }

    public DateTime? CancelledAt { get; set; }

    public User? User { get; set; }
}
