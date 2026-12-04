using GymManagementApi.DTOs;
using GymManagementApi.Models;

namespace GymManagementApi.Services.Interfaces;

public interface INotificationService
{
    /// <summary>Stages an in-app notification; it is persisted together with the caller's changes.</summary>
    Task StageAsync(int userId, string title, string message);

    /// <summary>E-mails a notice after the change is committed. Delivery failures are logged, not thrown.</summary>
    Task SendEmailAsync(User? user, string title, string message);

    Task<NotificationFeedDto> GetFeedAsync(int userId);
    Task MarkAllReadAsync(int userId);
}
