using GymManagementApi.Models;

namespace GymManagementApi.Repositories.Interfaces;

public interface IStaffInviteRepository
{
    Task<StaffInvite?> GetByIdAsync(int id);
    Task<StaffInvite?> GetByCodeForUpdateAsync(string normalizedCode);
    Task<List<StaffInvite>> GetAllAsync();
    Task AddAsync(StaffInvite invite);
    Task DeleteAsync(StaffInvite invite);
    Task SaveChangesAsync();
}
