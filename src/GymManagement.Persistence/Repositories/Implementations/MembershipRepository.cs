using GymManagementApi.Common;
using GymManagementApi.Models;
using GymManagementApi.Options;
using GymManagementApi.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace GymManagementApi.Repositories.Implementations;

public class MembershipRepository : IMembershipRepository
{
    private readonly AppDbContext _context;
    private readonly int _freezeDays;

    public MembershipRepository(AppDbContext context, IOptions<ClubOptions> options)
    {
        _context = context;
        _freezeDays = options.Value.FreezeDays;
    }

    public Task<PagedList<Membership>> GetPageAsync(int? userId, PagedQuery page) =>
        _context.Memberships
            .AsNoTracking()
            .Include(m => m.User)
            .Where(m => userId == null || m.UserId == userId)
            .OrderByDescending(m => m.Id)
            .ToPagedListAsync(page);

    public Task<Membership?> GetByIdAsync(int id) =>
        _context.Memberships.AsNoTracking().Include(m => m.User).FirstOrDefaultAsync(m => m.Id == id);

    public Task<Membership?> GetByIdWithUserAsync(int id) =>
        _context.Memberships.Include(m => m.User).FirstOrDefaultAsync(m => m.Id == id);

    public Task<Membership?> GetCurrentByUserIdAsync(int userId, DateTime now) =>
        _context.Memberships
            .Where(m => m.UserId == userId && m.Status == MembershipStatus.Active
                && m.StartDate <= now && m.EndDate >= now)
            .OrderByDescending(m => m.EndDate)
            .FirstOrDefaultAsync();

    public Task<Membership?> GetFrozenByUserIdAsync(int userId) =>
        _context.Memberships.FirstOrDefaultAsync(m => m.UserId == userId && m.Status == MembershipStatus.Frozen);

    public Task<List<Membership>> GetLiveByUserIdAsync(int userId, DateTime now) =>
        _context.Memberships
            .Where(m => m.UserId == userId
                && (m.Status == MembershipStatus.Active || m.Status == MembershipStatus.Frozen)
                && m.EndDate >= now)
            .OrderBy(m => m.StartDate)
            .ToListAsync();

    public Task<bool> HasCoverageAtAsync(int userId, DateTime moment) =>
        _context.Memberships.AnyAsync(m => m.UserId == userId
            && (m.Status == MembershipStatus.Active || m.Status == MembershipStatus.Frozen)
            && m.StartDate <= moment && m.EndDate >= moment);

    public async Task AutoExpireAsync(int? userId, DateTime now)
    {
        var unfreezeThreshold = now.AddDays(-_freezeDays);

        var thawed = await _context.Memberships
            .Where(m => m.Status == MembershipStatus.Frozen && m.FrozenAt != null && m.FrozenAt <= unfreezeThreshold
                && (userId == null || m.UserId == userId))
            .ToListAsync();

        foreach (var m in thawed)
        {
            m.FrozenAt = null;
            m.Status = m.EndDate < now ? MembershipStatus.Expired : MembershipStatus.Active;
        }

        var expired = await _context.Memberships
            .Where(m => m.Status == MembershipStatus.Active && m.EndDate < now && (userId == null || m.UserId == userId))
            .ToListAsync();

        foreach (var m in expired)
        {
            m.Status = MembershipStatus.Expired;
        }

        if (thawed.Count > 0 || expired.Count > 0)
        {
            await _context.SaveChangesAsync();
        }
    }

    public async Task AddAsync(Membership membership) => await _context.Memberships.AddAsync(membership);

    public Task<int> CountActiveAsync(DateTime now) =>
        _context.Memberships.CountAsync(m =>
            m.Status == MembershipStatus.Active && m.StartDate <= now && m.EndDate >= now);

    public Task<int> CountExpiredAsync(DateTime now) =>
        _context.Memberships.CountAsync(m =>
            m.Status == MembershipStatus.Expired || (m.Status == MembershipStatus.Active && m.EndDate < now));

    public Task SaveChangesAsync() => _context.SaveChangesAsync();
}
