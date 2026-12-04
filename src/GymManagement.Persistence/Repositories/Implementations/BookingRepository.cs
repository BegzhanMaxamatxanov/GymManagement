using GymManagementApi.Models;
using GymManagementApi.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace GymManagementApi.Repositories.Implementations;

public class BookingRepository : IBookingRepository
{
    private readonly AppDbContext _context;

    public BookingRepository(AppDbContext context)
    {
        _context = context;
    }

    public async Task<IEnumerable<SessionBooking>> GetAllAsync(int? userId = null, int? trainerId = null)
    {
        var query = _context.SessionBookings
            .AsNoTracking()
            .Include(b => b.User)
            .Include(b => b.Trainer)
            .AsQueryable();

        if (userId.HasValue)
        {
            query = query.Where(b => b.UserId == userId.Value);
        }

        if (trainerId.HasValue)
        {
            query = query.Where(b => b.TrainerId == trainerId.Value);
        }

        return await query.ToListAsync();
    }

    public async Task<SessionBooking?> GetByIdAsync(int id)
    {
        return await _context.SessionBookings
            .AsNoTracking()
            .Include(b => b.User)
            .Include(b => b.Trainer)
            .FirstOrDefaultAsync(b => b.Id == id);
    }

    public async Task<SessionBooking?> GetByIdTrackingAsync(int id)
    {
        return await _context.SessionBookings
            .Include(b => b.User)
            .Include(b => b.Trainer)
            .FirstOrDefaultAsync(b => b.Id == id);
    }

    public async Task<bool> HasActiveSlotConflictAsync(int trainerId, string sessionDate, string timeSlot, int? excludeId = null)
    {
        return await _context.SessionBookings.AnyAsync(b =>
            b.TrainerId == trainerId &&
            b.SessionDate == sessionDate &&
            b.TimeSlot == timeSlot &&
            (b.Status == BookingStatus.Pending || b.Status == BookingStatus.Confirmed) &&
            (!excludeId.HasValue || b.Id != excludeId.Value));
    }

    public async Task<bool> HasUserSlotConflictAsync(int userId, string sessionDate, string timeSlot, int? excludeId = null)
    {
        return await _context.SessionBookings.AnyAsync(b =>
            b.UserId == userId &&
            b.SessionDate == sessionDate &&
            b.TimeSlot == timeSlot &&
            (b.Status == BookingStatus.Pending || b.Status == BookingStatus.Confirmed) &&
            (!excludeId.HasValue || b.Id != excludeId.Value));
    }

    public async Task<List<string>> GetBookedSlotsAsync(int trainerId, string sessionDate)
    {
        return await _context.SessionBookings
            .AsNoTracking()
            .Where(b => b.TrainerId == trainerId &&
                        b.SessionDate == sessionDate &&
                        (b.Status == BookingStatus.Pending || b.Status == BookingStatus.Confirmed))
            .Select(b => b.TimeSlot)
            .Distinct()
            .ToListAsync();
    }

    public async Task AddAsync(SessionBooking booking)
    {
        await _context.SessionBookings.AddAsync(booking);
    }

    public Task DeleteAsync(SessionBooking booking)
    {
        _context.SessionBookings.Remove(booking);
        return Task.CompletedTask;
    }

    public async Task<int> CountAsync()
    {
        return await _context.SessionBookings.CountAsync();
    }

    public async Task<int> CountPendingAsync()
    {
        return await _context.SessionBookings.CountAsync(b => b.Status == BookingStatus.Pending);
    }

    public async Task<int> CountByDateAsync(string sessionDate)
    {
        return await _context.SessionBookings.CountAsync(b =>
            b.SessionDate == sessionDate &&
            (b.Status == BookingStatus.Pending || b.Status == BookingStatus.Confirmed));
    }

    public async Task<(string TrainerName, int BookingsCount)?> GetTopTrainerByBookingsAsync()
    {
        var top = await _context.SessionBookings
            .Where(b => b.Status != BookingStatus.Cancelled)
            .GroupBy(b => b.TrainerId)
            .Select(g => new { TrainerId = g.Key, Count = g.Count() })
            .OrderByDescending(x => x.Count)
            .ThenBy(x => x.TrainerId)
            .FirstOrDefaultAsync();

        if (top == null) return null;

        var trainer = await _context.Trainers.FindAsync(top.TrainerId);
        return trainer != null ? (trainer.Name, top.Count) : null;
    }

    public async Task SaveChangesAsync()
    {
        await _context.SaveChangesAsync();
    }
}
