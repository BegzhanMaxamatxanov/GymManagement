namespace GymManagementApi.Models;

public class WalletTransaction
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public decimal Amount { get; set; }
    public string Description { get; set; } = string.Empty;
    public WalletTransactionType Type { get; set; } = WalletTransactionType.TopUp;

    /// <summary>Account that performed the operation (an administrator for reception top-ups).</summary>
    public int? ActorUserId { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public User? User { get; set; }
}
