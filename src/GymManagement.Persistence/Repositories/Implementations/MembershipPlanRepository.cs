using GymManagementApi.Models;
using GymManagementApi.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace GymManagementApi.Repositories.Implementations;

public class MembershipPlanRepository : IMembershipPlanRepository
{
    private readonly AppDbContext _context;

    public MembershipPlanRepository(AppDbContext context) => _context = context;

    public Task<List<MembershipPlan>> GetAllAsync() =>
        _context.MembershipPlans.OrderBy(p => p.DurationMonths).ToListAsync();

    public Task<MembershipPlan?> GetByTypeAsync(MembershipType type) =>
        _context.MembershipPlans.FirstOrDefaultAsync(p => p.Type == type);

    public Task SaveChangesAsync() => _context.SaveChangesAsync();
}
