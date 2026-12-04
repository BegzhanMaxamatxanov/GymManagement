using GymManagementApi.Models;

namespace GymManagementApi.Services.Interfaces;

/// <summary>Money-side rules shared by every flow that cancels passes.</summary>
public interface IMembershipLedger
{
    /// <summary>
    /// Cancels a tracked pass, refunds its unused share and moves queued passes earlier.
    /// Must run inside a transaction that holds the user's row lock; the caller saves changes.
    /// </summary>
    /// <returns>The refunded amount.</returns>
    Task<decimal> CancelWithRefundAsync(User user, Membership membership, int actorUserId);

    /// <summary>Cancels every pass of the user that has not ended. Same transaction rules apply.</summary>
    Task<decimal> CancelAllAsync(User user, int actorUserId);
}
