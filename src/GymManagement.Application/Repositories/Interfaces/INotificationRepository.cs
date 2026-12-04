using GymManagementApi.Models;

namespace GymManagementApi.Repositories.Interfaces;

public interface INotificationRepository
{
    Task AddAsync(Notification notification);
    Task<List<Notification>> GetLatestAsync(int userId, int limit);
    Task<int> CountUnreadAsync(int userId);
    Task MarkAllReadAsync(int userId, DateTime now);
    Task SaveChangesAsync();
}
