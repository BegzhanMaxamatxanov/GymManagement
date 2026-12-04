using GymManagementApi.Models;
using GymManagementApi.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace GymManagementApi.Repositories.Implementations;

public class StaffInviteRepository : IStaffInviteRepository
{
    private readonly AppDbContext _context;

    public StaffInviteRepository(AppDbContext context)
    {
        _context = context;
    }

    public async Task<StaffInvite?> GetByIdAsync(int id)
    {
        return await _context.StaffInvites.FindAsync(id);
    }

    public async Task<StaffInvite?> GetByCodeForUpdateAsync(string normalizedCode)
    {
        var code = normalizedCode.Trim().ToUpperInvariant();
        if (_context.Database.IsRelational())
        {
            return await _context.StaffInvites
                .FromSqlInterpolated($"SELECT * FROM \"StaffInvites\" WHERE UPPER(\"Code\") = {code} FOR UPDATE")
                .FirstOrDefaultAsync();
        }

        return await _context.StaffInvites
            .FirstOrDefaultAsync(i => i.Code.ToUpper() == code);
    }

    public async Task<List<StaffInvite>> GetAllAsync()
    {
        return await _context.StaffInvites
            .AsNoTracking()
            .OrderByDescending(i => i.Id)
            .ToListAsync();
    }

    public async Task<bool> AnyAsync()
    {
        return await _context.StaffInvites.AnyAsync();
    }

    public async Task AddAsync(StaffInvite invite)
    {
        await _context.StaffInvites.AddAsync(invite);
    }

    public Task DeleteAsync(StaffInvite invite)
    {
        _context.StaffInvites.Remove(invite);
        return Task.CompletedTask;
    }

    public async Task SaveChangesAsync()
    {
        await _context.SaveChangesAsync();
    }
}
