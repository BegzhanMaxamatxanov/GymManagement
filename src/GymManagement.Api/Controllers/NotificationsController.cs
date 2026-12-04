using GymManagementApi.DTOs;
using GymManagementApi.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GymManagementApi.Controllers;

[Route("api/notifications")]
[Authorize]
public class NotificationsController : ApiController
{
    private readonly INotificationService _notifications;

    public NotificationsController(INotificationService notifications) => _notifications = notifications;

    [HttpGet]
    public async Task<ActionResult<NotificationFeedDto>> Get() => Ok(await _notifications.GetFeedAsync(Caller.Id));

    [HttpPost("read")]
    public async Task<IActionResult> MarkAllRead()
    {
        await _notifications.MarkAllReadAsync(Caller.Id);
        return NoContent();
    }
}
