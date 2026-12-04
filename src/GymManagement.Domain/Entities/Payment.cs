namespace GymManagementApi.Models;

/// <summary>Club revenue ledger. Refunds are stored as negative amounts.</summary>
public class Payment
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public User? User { get; set; }
    public int? MembershipId { get; set; }
    public decimal Amount { get; set; }
    public PaymentMethod Method { get; set; }
    public string Description { get; set; } = string.Empty;
    public int? ActorUserId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
