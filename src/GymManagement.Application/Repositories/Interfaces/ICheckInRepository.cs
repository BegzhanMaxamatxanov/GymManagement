using GymManagementApi.Models;

namespace GymManagementApi.Repositories.Interfaces;

public interface ICheckInRepository
{
    Task<IReadOnlyList<CheckIn>> GetHistoryAsync(int? userId, int limit = 50);
    Task<CheckIn?> GetLastGrantedAsync(int userId);
    Task AddAsync(CheckIn checkIn);
    Task<int> CountGrantedSinceAsync(DateTime sinceUtc);
    Task SaveChangesAsync();
}
