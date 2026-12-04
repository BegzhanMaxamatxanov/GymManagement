using GymManagementApi.Common;
using GymManagementApi.Models;

namespace GymManagementApi.Repositories.Interfaces;

public interface IMembershipRepository
{
    Task<PagedList<Membership>> GetPageAsync(int? userId, PagedQuery page);
    Task<Membership?> GetByIdAsync(int id);
    Task<Membership?> GetByIdWithUserAsync(int id);

    /// <summary>The pass that grants access right now: active, already started and not ended.</summary>
    Task<Membership?> GetCurrentByUserIdAsync(int userId, DateTime now);

    Task<Membership?> GetFrozenByUserIdAsync(int userId);

    /// <summary>Tracked active (including queued) and frozen passes that have not ended, earliest first.</summary>
    Task<List<Membership>> GetLiveByUserIdAsync(int userId, DateTime now);

    /// <summary>True when an active or frozen pass covers the given moment.</summary>
    Task<bool> HasCoverageAtAsync(int userId, DateTime moment);

    Task AutoExpireAsync(int? userId, DateTime now);
    Task AddAsync(Membership membership);
    Task<int> CountActiveAsync(DateTime now);
    Task<int> CountExpiredAsync(DateTime now);
    Task SaveChangesAsync();
}
