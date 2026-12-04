using GymManagementApi.Models;

namespace GymManagementApi.Repositories.Interfaces;

public interface IBookingRepository
{
    Task<IEnumerable<SessionBooking>> GetAllAsync(int? userId = null, int? trainerId = null);
    Task<SessionBooking?> GetByIdAsync(int id);
    Task<SessionBooking?> GetByIdTrackingAsync(int id);
    Task<bool> HasActiveSlotConflictAsync(int trainerId, string sessionDate, string timeSlot, int? excludeId = null);
    Task<bool> HasUserSlotConflictAsync(int userId, string sessionDate, string timeSlot, int? excludeId = null);
    Task<List<string>> GetBookedSlotsAsync(int trainerId, string sessionDate);
    Task AddAsync(SessionBooking booking);
    Task DeleteAsync(SessionBooking booking);
    Task<int> CountAsync();
    Task<int> CountPendingAsync();
    Task<int> CountByDateAsync(string sessionDate);
    Task<(string TrainerName, int BookingsCount)?> GetTopTrainerByBookingsAsync();
    Task SaveChangesAsync();
}
