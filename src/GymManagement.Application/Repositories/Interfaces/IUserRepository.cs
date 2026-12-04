using GymManagementApi.Models;

namespace GymManagementApi.Repositories.Interfaces;

public interface IUserRepository
{
    Task<User?> GetByIdAsync(int id);
    Task<User?> GetByIdForUpdateAsync(int id);
    Task<List<User>> GetAllWithDetailsAsync();
    Task<TResult> ExecuteInTransactionAsync<TResult>(Func<Task<TResult>> action, Func<TResult, bool>? shouldCommit = null);
    Task<User?> GetByEmailAsync(string email);
    Task<User?> GetByEmailForUpdateAsync(string email);
    Task<User?> GetByRegistrationTokenForUpdateAsync(string registrationToken);
    Task<bool> EmailExistsAsync(string email);
    Task<bool> PhoneExistsAsync(string normalizedPhone);
    Task DeleteStalePendingUsersAsync(DateTime createdBeforeUtc);
    Task AddAsync(User user);
    Task UpdateAsync(User user);
    Task<int> CountByRoleAsync(UserRole role);
    Task SaveChangesAsync();
}
