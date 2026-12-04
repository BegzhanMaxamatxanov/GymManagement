using GymManagementApi.Common;
using GymManagementApi.Models;
using GymManagementApi.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace GymManagementApi.Repositories.Implementations;

public class UserRepository : IUserRepository
{
    private readonly AppDbContext _context;

    public UserRepository(AppDbContext context) => _context = context;

    public async Task<User?> GetByIdAsync(int id) => await _context.Users.FindAsync(id);

    public Task<User?> GetByIdForUpdateAsync(int id) =>
        RefreshAsync(_context.Users.FromSqlInterpolated($"SELECT * FROM \"Users\" WHERE \"Id\" = {id} FOR UPDATE"));

    public Task<PagedList<User>> GetPageWithDetailsAsync(string? search, UserRole? role, PagedQuery page)
    {
        var query = _context.Users
            .AsNoTracking()
            .AsSplitQuery()
            .Include(u => u.Memberships)
            .Include(u => u.SessionBookings)
            .Where(u => u.DeletedAt == null);

        if (role is { } r) query = query.Where(u => u.Role == r);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var q = search.Trim().ToLower();
            query = query.Where(u => u.Name.ToLower().Contains(q) || u.Email.ToLower().Contains(q)
                || (u.PhoneNumber != null && u.PhoneNumber.Contains(q)));
        }

        return query.OrderBy(u => u.Id).ToPagedListAsync(page);
    }

    public async Task<TResult> ExecuteInTransactionAsync<TResult>(Func<Task<TResult>> action, Func<TResult, bool>? shouldCommit = null)
    {
        await using var tx = await _context.Database.BeginTransactionAsync();
        var result = await action();
        if (shouldCommit == null || shouldCommit(result))
        {
            await tx.CommitAsync();
        }
        else
        {
            await tx.RollbackAsync();
            _context.ChangeTracker.Clear();
        }

        return result;
    }

    public Task<User?> GetByEmailAsync(string email)
    {
        var normalized = email.Trim().ToLowerInvariant();
        return _context.Users.FirstOrDefaultAsync(u => u.Email.ToLower() == normalized);
    }

    public Task<User?> GetByEmailForUpdateAsync(string email)
    {
        var normalized = email.Trim().ToLowerInvariant();
        return RefreshAsync(_context.Users.FromSqlInterpolated(
            $"SELECT * FROM \"Users\" WHERE LOWER(\"Email\") = {normalized} FOR UPDATE"));
    }

    public async Task<User?> GetByRegistrationTokenForUpdateAsync(string registrationToken)
    {
        if (string.IsNullOrWhiteSpace(registrationToken)) return null;
        return await RefreshAsync(_context.Users.FromSqlInterpolated(
            $"SELECT * FROM \"Users\" WHERE \"RegistrationToken\" = {registrationToken} FOR UPDATE"));
    }

    public Task<User?> GetByGatePassAsync(string code, DateTime now) =>
        _context.Users.FirstOrDefaultAsync(u => u.GatePassCode == code && u.GatePassExpiresAt > now);

    public Task<bool> PhoneExistsAsync(string normalizedPhone, int? excludeUserId = null) =>
        _context.Users.AnyAsync(u => u.PhoneNumber == normalizedPhone && (excludeUserId == null || u.Id != excludeUserId));

    public async Task DeleteStalePendingUsersAsync(DateTime createdBeforeUtc)
    {
        var stale = await _context.Users
            .Where(u => !u.IsRegistrationCompleted && u.CreatedAt < createdBeforeUtc)
            .ToListAsync();
        if (stale.Count == 0) return;

        var staleIds = stale.Select(u => u.Id).ToList();
        var staleOtps = await _context.EmailOtps
            .Where(o => o.TargetUserId != null && staleIds.Contains(o.TargetUserId.Value))
            .ToListAsync();
        _context.EmailOtps.RemoveRange(staleOtps);
        _context.Users.RemoveRange(stale);
    }

    public async Task AddAsync(User user) => await _context.Users.AddAsync(user);

    public Task<int> CountByRoleAsync(UserRole role) =>
        _context.Users.CountAsync(u => u.Role == role && u.DeletedAt == null);

    public Task SaveChangesAsync() => _context.SaveChangesAsync();

    /// <summary>
    /// A row lock is useless if EF hands back an instance cached before the lock was taken,
    /// so an already tracked, unmodified entity is reloaded.
    /// </summary>
    private async Task<User?> RefreshAsync(IQueryable<User> lockingQuery)
    {
        var user = await lockingQuery.FirstOrDefaultAsync();
        if (user != null && _context.Entry(user).State == EntityState.Unchanged)
        {
            await _context.Entry(user).ReloadAsync();
        }

        return user;
    }
}
