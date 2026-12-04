using GymManagementApi.Models;
using GymManagementApi.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace GymManagementApi.Repositories.Implementations;

public class NotificationRepository : INotificationRepository
{
    private readonly AppDbContext _context;

    public NotificationRepository(AppDbContext context) => _context = context;

    public async Task AddAsync(Notification notification) => await _context.Notifications.AddAsync(notification);

    public Task<List<Notification>> GetLatestAsync(int userId, int limit) =>
        _context.Notifications
            .AsNoTracking()
            .Where(n => n.UserId == userId)
            .OrderByDescending(n => n.CreatedAt)
            .ThenByDescending(n => n.Id)
            .Take(limit)
            .ToListAsync();

    public Task<int> CountUnreadAsync(int userId) =>
        _context.Notifications.CountAsync(n => n.UserId == userId && n.ReadAt == null);

    public Task MarkAllReadAsync(int userId, DateTime now) =>
        _context.Notifications
            .Where(n => n.UserId == userId && n.ReadAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(n => n.ReadAt, now));

    public Task SaveChangesAsync() => _context.SaveChangesAsync();
}
