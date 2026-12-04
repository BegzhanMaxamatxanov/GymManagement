using GymManagementApi.Models;

namespace GymManagementApi.Repositories.Interfaces;

public interface IPaymentRepository
{
    Task AddAsync(Payment payment);

    /// <summary>Net revenue (sales minus refunds) within the optional half-open UTC range.</summary>
    Task<decimal> GetNetRevenueAsync(DateTime? fromUtc = null, DateTime? toUtc = null);

    Task<List<Payment>> GetRangeAsync(DateTime fromUtc, DateTime toUtc);
}
