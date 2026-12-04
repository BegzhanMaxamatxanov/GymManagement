using GymManagementApi.Models;
using GymManagementApi.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace GymManagementApi.Repositories.Implementations;

public class CheckInRepository : ICheckInRepository
{
    private readonly AppDbContext _context;

    public CheckInRepository(AppDbContext context) => _context = context;

    public async Task<IReadOnlyList<CheckIn>> GetHistoryAsync(int? userId, int limit = 50) =>
        await _context.CheckIns
            .AsNoTracking()
            .Include(c => c.User)
            .Where(c => userId == null || c.UserId == userId)
            .OrderByDescending(c => c.CheckInTime)
            .Take(limit)
            .ToListAsync();

    public Task<CheckIn?> GetLastGrantedAsync(int userId) =>
        _context.CheckIns
            .AsNoTracking()
            .Where(c => c.UserId == userId && c.Status == CheckInStatus.Granted)
            .OrderByDescending(c => c.CheckInTime)
            .FirstOrDefaultAsync();

    public async Task AddAsync(CheckIn checkIn) => await _context.CheckIns.AddAsync(checkIn);

    public Task<int> CountGrantedSinceAsync(DateTime sinceUtc) =>
        _context.CheckIns.CountAsync(c => c.CheckInTime >= sinceUtc && c.Status == CheckInStatus.Granted);

    public Task SaveChangesAsync() => _context.SaveChangesAsync();
}
