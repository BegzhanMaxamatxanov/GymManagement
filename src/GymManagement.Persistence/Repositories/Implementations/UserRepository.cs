using GymManagementApi.Models;
using GymManagementApi.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace GymManagementApi.Repositories.Implementations;

public class UserRepository : IUserRepository
{
    private readonly AppDbContext _context;

    public UserRepository(AppDbContext context)
    {
        _context = context;
    }

    public async Task<User?> GetByIdAsync(int id)
    {
        return await _context.Users.FindAsync(id);
    }

    public async Task<List<User>> GetAllWithDetailsAsync()
    {
        return await _context.Users
            .AsNoTracking()
            .Include(u => u.Memberships)
            .Include(u => u.SessionBookings)
            .OrderBy(u => u.Id)
            .ToListAsync();
    }

    public async Task<User?> GetByIdForUpdateAsync(int id)
    {
        if (_context.Database.IsRelational())
        {
            return await _context.Users
                .FromSqlInterpolated($"SELECT * FROM \"Users\" WHERE \"Id\" = {id} FOR UPDATE")
                .FirstOrDefaultAsync();
        }

        return await _context.Users.FindAsync(id);
    }

    public async Task<TResult> ExecuteInTransactionAsync<TResult>(Func<Task<TResult>> action, Func<TResult, bool>? shouldCommit = null)
    {
        if (!_context.Database.IsRelational())
        {
            return await action();
        }

        await using var tx = await _context.Database.BeginTransactionAsync();
        try
        {
            var result = await action();
            if (shouldCommit == null || shouldCommit(result))
            {
                await tx.CommitAsync();
            }
            else
            {
                await tx.RollbackAsync();
            }
            return result;
        }
        catch
        {
            await tx.RollbackAsync();
            throw;
        }
    }

    public async Task<User?> GetByEmailAsync(string email)
    {
        var normalized = email.Trim().ToLowerInvariant();
        return await _context.Users.FirstOrDefaultAsync(u => u.Email.ToLower() == normalized);
    }

    public async Task<User?> GetByEmailForUpdateAsync(string email)
    {
        var normalized = email.Trim().ToLowerInvariant();
        if (_context.Database.IsRelational())
        {
            return await _context.Users
                .FromSqlInterpolated($"SELECT * FROM \"Users\" WHERE LOWER(\"Email\") = {normalized} FOR UPDATE")
                .FirstOrDefaultAsync();
        }

        return await _context.Users.FirstOrDefaultAsync(u => u.Email.ToLower() == normalized);
    }

    public async Task<User?> GetByRegistrationTokenForUpdateAsync(string registrationToken)
    {
        if (string.IsNullOrWhiteSpace(registrationToken)) return null;
        if (_context.Database.IsRelational())
        {
            return await _context.Users
                .FromSqlInterpolated($"SELECT * FROM \"Users\" WHERE \"RegistrationToken\" = {registrationToken} FOR UPDATE")
                .FirstOrDefaultAsync();
        }

        return await _context.Users.FirstOrDefaultAsync(u => u.RegistrationToken == registrationToken);
    }

    public async Task<bool> EmailExistsAsync(string email)
    {
        var normalized = email.Trim().ToLowerInvariant();
        return await _context.Users.AnyAsync(u => u.Email.ToLower() == normalized);
    }

    public async Task<bool> PhoneExistsAsync(string normalizedPhone)
    {
        return await _context.Users.AnyAsync(u => u.PhoneNumber != null && u.PhoneNumber == normalizedPhone);
    }

    public async Task DeleteStalePendingUsersAsync(DateTime createdBeforeUtc)
    {
        var stale = await _context.Users
            .Where(u => !u.IsRegistrationCompleted && u.CreatedAt < createdBeforeUtc)
            .ToListAsync();
        if (stale.Count > 0)
        {
            var staleIds = stale.Select(u => u.Id).ToList();
            var staleOtps = await _context.PhoneOtpCodes
                .Where(o => o.TargetUserId.HasValue && staleIds.Contains(o.TargetUserId.Value))
                .ToListAsync();
            if (staleOtps.Count > 0)
            {
                _context.PhoneOtpCodes.RemoveRange(staleOtps);
            }
            _context.Users.RemoveRange(stale);
        }
    }

    public async Task AddAsync(User user)
    {
        await _context.Users.AddAsync(user);
    }

    public Task UpdateAsync(User user)
    {
        _context.Users.Update(user);
        return Task.CompletedTask;
    }

    public async Task<int> CountByRoleAsync(UserRole role)
    {
        return await _context.Users.CountAsync(u => u.Role == role);
    }

    public async Task SaveChangesAsync()
    {
        await _context.SaveChangesAsync();
    }
}
