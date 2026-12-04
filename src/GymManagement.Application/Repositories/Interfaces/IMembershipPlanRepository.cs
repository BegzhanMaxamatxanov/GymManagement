using GymManagementApi.Models;

namespace GymManagementApi.Repositories.Interfaces;

public interface IMembershipPlanRepository
{
    Task<List<MembershipPlan>> GetAllAsync();
    Task<MembershipPlan?> GetByTypeAsync(MembershipType type);
    Task SaveChangesAsync();
}
