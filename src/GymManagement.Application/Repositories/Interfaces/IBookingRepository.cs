using GymManagementApi.Common;
using GymManagementApi.Models;

namespace GymManagementApi.Repositories.Interfaces;

/// <summary>Filters applied in the database when listing bookings.</summary>
public sealed record BookingFilter(
    int? UserId = null,
    int? TrainerId = null,
    BookingStatus? Status = null,
    DateOnly? From = null,
    DateOnly? To = null,
    string? Search = null);

public interface IBookingRepository
{
    Task<PagedList<SessionBooking>> GetPageAsync(BookingFilter filter, PagedQuery page);
    Task<SessionBooking?> GetByIdAsync(int id);
    Task<SessionBooking?> GetByIdTrackingAsync(int id);
    Task<bool> HasActiveSlotConflictAsync(int trainerId, DateOnly date, TimeOnly slot, int? excludeId = null);
    Task<bool> HasUserSlotConflictAsync(int userId, DateOnly date, TimeOnly slot, int? excludeId = null);
    Task<List<TimeOnly>> GetBookedSlotsAsync(int trainerId, DateOnly date);

    /// <summary>Tracked pending or confirmed bookings starting at or after the given moment (club time).</summary>
    Task<List<SessionBooking>> GetUpcomingActiveAsync(int? userId, int? trainerId, DateOnly date, TimeOnly time);

    /// <summary>Cancels requests the coach never confirmed before their start time.</summary>
    Task<int> CancelStalePendingAsync(DateOnly date, TimeOnly time);

    Task<List<User>> GetClientsOfTrainerAsync(int trainerId);
    Task<bool> IsClientOfTrainerAsync(int trainerId, int userId);
    Task<int> CountCompletedByTrainerAsync(int trainerId);
    Task<Dictionary<int, int>> GetCompletedCountsByTrainerAsync();
    Task AddAsync(SessionBooking booking);
    Task DeleteAsync(SessionBooking booking);
    Task<int> CountAsync();
    Task<int> CountPendingAsync();
    Task<int> CountActiveByDateAsync(DateOnly date);
    Task<(string TrainerName, int BookingsCount)?> GetTopTrainerByBookingsAsync();
    Task SaveChangesAsync();
}
