using GymManagementApi.Models;
using GymManagementApi.Repositories.Interfaces;
using GymManagementApi.Services;
using GymManagementApi.Services.Interfaces;

namespace GymManagementApi.Services.Implementations;

/// <inheritdoc />
public class BookingCancellation : IBookingCancellation
{
    private readonly IBookingRepository _bookings;
    private readonly INotificationService _notifications;
    private readonly IClubClock _clock;

    public BookingCancellation(IBookingRepository bookings, INotificationService notifications, IClubClock clock)
    {
        _bookings = bookings;
        _notifications = notifications;
        _clock = clock;
    }

    public async Task<int> CancelUpcomingAsync(int? clientId, int? trainerId, string reason)
    {
        var now = _clock.LocalNow;
        var upcoming = await _bookings.GetUpcomingActiveAsync(clientId, trainerId, DateOnly.FromDateTime(now), TimeOnly.FromDateTime(now));
        foreach (var booking in upcoming)
        {
            booking.Status = BookingStatus.Cancelled;
            BookingMessages.AppendNote(booking, $"Отменено: {reason}");
            var text = $"Тренировка {BookingMessages.When(booking)} отменена: {reason}.";
            if (clientId == null) await _notifications.StageAsync(booking.UserId, "Тренировка отменена", text);
            if (trainerId == null && booking.Trainer?.UserId is { } coach)
            {
                await _notifications.StageAsync(coach, "Тренировка отменена", text);
            }
        }
        return upcoming.Count;
    }
}
