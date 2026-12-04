using GymManagementApi.DTOs;
using GymManagementApi.Models;
using GymManagementApi.Repositories.Interfaces;
using GymManagementApi.Services;
using GymManagementApi.Services.Interfaces;
using Microsoft.Extensions.Logging;

namespace GymManagementApi.Services.Implementations;

public class NotificationService : INotificationService
{
    private readonly INotificationRepository _repository;
    private readonly IEmailSender _email;
    private readonly IClubClock _clock;
    private readonly ILogger<NotificationService> _logger;

    public NotificationService(INotificationRepository repository, IEmailSender email, IClubClock clock, ILogger<NotificationService> logger)
    {
        _repository = repository;
        _email = email;
        _clock = clock;
        _logger = logger;
    }

    public Task StageAsync(int userId, string title, string message) =>
        _repository.AddAsync(new Notification { UserId = userId, Title = title, Message = message, CreatedAt = _clock.UtcNow });

    public async Task SendEmailAsync(User? user, string title, string message)
    {
        if (user == null || user.DeletedAt != null) return;
        try
        {
            await _email.SendAsync(EmailTemplates.Notice(user.Email, user.Name, title, message));
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogWarning(ex, "Notification e-mail to user {UserId} was not delivered", user.Id);
        }
    }

    public async Task<NotificationFeedDto> GetFeedAsync(int userId)
    {
        var items = await _repository.GetLatestAsync(userId, 30);
        return new NotificationFeedDto(
            await _repository.CountUnreadAsync(userId),
            items.Select(n => new NotificationDto(n.Id, n.Title, n.Message, n.CreatedAt, n.ReadAt != null)).ToList());
    }

    public Task MarkAllReadAsync(int userId) => _repository.MarkAllReadAsync(userId, _clock.UtcNow);
}
