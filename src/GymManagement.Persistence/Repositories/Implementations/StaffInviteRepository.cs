using GymManagementApi.Models;
using GymManagementApi.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace GymManagementApi.Repositories.Implementations;

public class StaffInviteRepository : IStaffInviteRepository
{
    private readonly AppDbContext _context;

    public StaffInviteRepository(AppDbContext context) => _context = context;

    public async Task<StaffInvite?> GetByIdAsync(int id) => await _context.StaffInvites.FindAsync(id);

    public Task<StaffInvite?> GetByCodeForUpdateAsync(string normalizedCode)
    {
        var code = normalizedCode.Trim().ToUpperInvariant();
        return _context.StaffInvites
            .FromSqlInterpolated($"SELECT * FROM \"StaffInvites\" WHERE UPPER(\"Code\") = {code} FOR UPDATE")
            .FirstOrDefaultAsync();
    }

    public Task<List<StaffInvite>> GetAllAsync() =>
        _context.StaffInvites.AsNoTracking().OrderByDescending(i => i.Id).ToListAsync();

    public async Task AddAsync(StaffInvite invite) => await _context.StaffInvites.AddAsync(invite);

    public Task DeleteAsync(StaffInvite invite)
    {
        _context.StaffInvites.Remove(invite);
        return Task.CompletedTask;
    }

    public Task SaveChangesAsync() => _context.SaveChangesAsync();
}
