using GymManagementApi.Common;
using GymManagementApi.Models;

namespace GymManagementApi.Repositories.Interfaces;

public interface IUserRepository
{
    Task<User?> GetByIdAsync(int id);
    Task<User?> GetByIdForUpdateAsync(int id);
    Task<PagedList<User>> GetPageWithDetailsAsync(string? search, UserRole? role, PagedQuery page);
    Task<TResult> ExecuteInTransactionAsync<TResult>(Func<Task<TResult>> action, Func<TResult, bool>? shouldCommit = null);
    Task<User?> GetByEmailAsync(string email);
    Task<User?> GetByEmailForUpdateAsync(string email);
    Task<User?> GetByRegistrationTokenForUpdateAsync(string registrationToken);
    Task<User?> GetByGatePassAsync(string code, DateTime now);
    Task<bool> PhoneExistsAsync(string normalizedPhone, int? excludeUserId = null);
    Task DeleteStalePendingUsersAsync(DateTime createdBeforeUtc);
    Task AddAsync(User user);
    Task<int> CountByRoleAsync(UserRole role);
    Task SaveChangesAsync();
}
