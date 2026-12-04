using GymManagementApi.Models;
using GymManagementApi.Repositories.Interfaces;
using GymManagementApi.Services;
using GymManagementApi.Services.Interfaces;

namespace GymManagementApi.Services.Implementations;

/// <inheritdoc />
public class MembershipLedger : IMembershipLedger
{
    private readonly IMembershipRepository _memberships;
    private readonly IWalletRepository _wallet;
    private readonly IPaymentRepository _payments;
    private readonly IClubClock _clock;

    public MembershipLedger(IMembershipRepository memberships, IWalletRepository wallet, IPaymentRepository payments, IClubClock clock)
    {
        _memberships = memberships;
        _wallet = wallet;
        _payments = payments;
        _clock = clock;
    }

    public async Task<decimal> CancelWithRefundAsync(User user, Membership membership, int actorUserId)
    {
        var live = await _memberships.GetLiveByUserIdAsync(user.Id, _clock.UtcNow);
        return await CancelOneAsync(user, membership, live, actorUserId);
    }

    public async Task<decimal> CancelAllAsync(User user, int actorUserId)
    {
        var live = await _memberships.GetLiveByUserIdAsync(user.Id, _clock.UtcNow);
        var total = 0m;
        // Latest first, so that nothing needs to be shifted while everything is being cancelled.
        foreach (var membership in live.OrderByDescending(m => m.StartDate).ToList())
        {
            total += await CancelOneAsync(user, membership, live, actorUserId);
            live.Remove(membership);
        }
        return total;
    }

    private async Task<decimal> CancelOneAsync(User user, Membership membership, List<Membership> live, int actorUserId)
    {
        var now = _clock.UtcNow;
        var start = UtcDates.Normalize(membership.StartDate);
        var end = UtcDates.Normalize(membership.EndDate);

        // Time spent frozen is not consumed.
        var reference = membership.Status == MembershipStatus.Frozen && membership.FrozenAt is { } frozenAt
            ? UtcDates.Normalize(frozenAt)
            : now;
        var total = end - start;
        var unused = end - (reference > start ? reference : start);
        var share = total <= TimeSpan.Zero || unused <= TimeSpan.Zero
            ? 0m
            : Math.Min(1m, (decimal)(unused.TotalSeconds / total.TotalSeconds));
        var refund = Math.Round(membership.PricePaid * share, 2, MidpointRounding.ToZero);

        membership.Status = MembershipStatus.Cancelled;
        membership.CancelledAt = now;
        membership.FrozenAt = null;

        // Queued passes move up by the time that has been freed.
        var freed = end - (start > now ? start : now);
        if (freed > TimeSpan.Zero)
        {
            foreach (var later in live.Where(m => m.Id != membership.Id && m.StartDate > now && m.StartDate >= membership.StartDate))
            {
                var shift = later.StartDate - now < freed ? later.StartDate - now : freed;
                later.StartDate -= shift;
                later.EndDate -= shift;
            }
        }

        if (refund > 0)
        {
            user.Balance += refund;
            var description = $"Возврат за абонемент #{membership.Id}";
            await _wallet.AddTransactionAsync(new WalletTransaction
            {
                UserId = user.Id,
                Amount = refund,
                Description = description,
                Type = WalletTransactionType.Refund,
                ActorUserId = actorUserId,
                CreatedAt = now
            });
            await _payments.AddAsync(new Payment
            {
                UserId = user.Id,
                MembershipId = membership.Id,
                Amount = -refund,
                Method = PaymentMethod.Wallet,
                Description = description,
                ActorUserId = actorUserId,
                CreatedAt = now
            });
        }

        return refund;
    }
}
