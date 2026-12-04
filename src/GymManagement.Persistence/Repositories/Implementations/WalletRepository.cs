using GymManagementApi.Models;
using GymManagementApi.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace GymManagementApi.Repositories.Implementations;

public class WalletRepository : IWalletRepository
{
    private readonly AppDbContext _context;

    public WalletRepository(AppDbContext context) => _context = context;

    public async Task<IReadOnlyList<WalletTransaction>> GetTransactionsByUserIdAsync(int userId, int limit = 30) =>
        await _context.WalletTransactions
            .AsNoTracking()
            .Where(t => t.UserId == userId)
            .OrderByDescending(t => t.CreatedAt)
            .ThenByDescending(t => t.Id)
            .Take(limit)
            .ToListAsync();

    public async Task AddTransactionAsync(WalletTransaction transaction) =>
        await _context.WalletTransactions.AddAsync(transaction);

    public Task SaveChangesAsync() => _context.SaveChangesAsync();
}
