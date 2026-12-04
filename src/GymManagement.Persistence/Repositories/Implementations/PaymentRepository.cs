using GymManagementApi.Models;
using GymManagementApi.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace GymManagementApi.Repositories.Implementations;

public class PaymentRepository : IPaymentRepository
{
    private readonly AppDbContext _context;

    public PaymentRepository(AppDbContext context) => _context = context;

    public async Task AddAsync(Payment payment) => await _context.Payments.AddAsync(payment);

    public async Task<decimal> GetNetRevenueAsync(DateTime? fromUtc = null, DateTime? toUtc = null) =>
        await _context.Payments
            .Where(p => (fromUtc == null || p.CreatedAt >= fromUtc) && (toUtc == null || p.CreatedAt < toUtc))
            .SumAsync(p => (decimal?)p.Amount) ?? 0m;

    public Task<List<Payment>> GetRangeAsync(DateTime fromUtc, DateTime toUtc) =>
        _context.Payments
            .AsNoTracking()
            .Include(p => p.User)
            .Where(p => p.CreatedAt >= fromUtc && p.CreatedAt < toUtc)
            .OrderBy(p => p.CreatedAt)
            .ToListAsync();
}
