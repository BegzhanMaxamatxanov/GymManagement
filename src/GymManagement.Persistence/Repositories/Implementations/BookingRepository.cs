using GymManagementApi.Common;
using GymManagementApi.Models;
using GymManagementApi.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace GymManagementApi.Repositories.Implementations;

public class BookingRepository : IBookingRepository
{
    private readonly AppDbContext _context;

    public BookingRepository(AppDbContext context) => _context = context;

    private IQueryable<SessionBooking> Active =>
        _context.SessionBookings.Where(b => b.Status == BookingStatus.Pending || b.Status == BookingStatus.Confirmed);

    private IQueryable<SessionBooking> Detailed =>
        _context.SessionBookings.Include(b => b.User).Include(b => b.Trainer);

    public Task<PagedList<SessionBooking>> GetPageAsync(BookingFilter filter, PagedQuery page)
    {
        var query = Detailed.AsNoTracking();

        if (filter.UserId is { } userId) query = query.Where(b => b.UserId == userId);
        if (filter.TrainerId is { } trainerId) query = query.Where(b => b.TrainerId == trainerId);
        if (filter.Status is { } status) query = query.Where(b => b.Status == status);
        if (filter.From is { } from) query = query.Where(b => b.SessionDate >= from);
        if (filter.To is { } to) query = query.Where(b => b.SessionDate <= to);

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var q = filter.Search.Trim().ToLower();
            query = query.Where(b =>
                b.User!.Name.ToLower().Contains(q) ||
                b.User!.Email.ToLower().Contains(q) ||
                b.Trainer!.Name.ToLower().Contains(q) ||
                b.Notes.ToLower().Contains(q) ||
                b.SessionType.ToLower().Contains(q));
        }

        return query
            .OrderByDescending(b => b.SessionDate)
            .ThenBy(b => b.TimeSlot)
            .ThenByDescending(b => b.Id)
            .ToPagedListAsync(page);
    }

    public Task<SessionBooking?> GetByIdAsync(int id) =>
        Detailed.AsNoTracking().FirstOrDefaultAsync(b => b.Id == id);

    public Task<SessionBooking?> GetByIdTrackingAsync(int id) =>
        Detailed.FirstOrDefaultAsync(b => b.Id == id);

    public Task<bool> HasActiveSlotConflictAsync(int trainerId, DateOnly date, TimeOnly slot, int? excludeId = null) =>
        Active.AnyAsync(b => b.TrainerId == trainerId && b.SessionDate == date && b.TimeSlot == slot
            && (excludeId == null || b.Id != excludeId));

    public Task<bool> HasUserSlotConflictAsync(int userId, DateOnly date, TimeOnly slot, int? excludeId = null) =>
        Active.AnyAsync(b => b.UserId == userId && b.SessionDate == date && b.TimeSlot == slot
            && (excludeId == null || b.Id != excludeId));

    public Task<List<TimeOnly>> GetBookedSlotsAsync(int trainerId, DateOnly date) =>
        Active.Where(b => b.TrainerId == trainerId && b.SessionDate == date)
            .Select(b => b.TimeSlot)
            .Distinct()
            .ToListAsync();

    public Task<List<SessionBooking>> GetUpcomingActiveAsync(int? userId, int? trainerId, DateOnly date, TimeOnly time) =>
        Active.Include(b => b.User).Include(b => b.Trainer)
            .Where(b => (userId == null || b.UserId == userId)
                && (trainerId == null || b.TrainerId == trainerId)
                && (b.SessionDate > date || (b.SessionDate == date && b.TimeSlot >= time)))
            .ToListAsync();

    public async Task<int> CancelStalePendingAsync(DateOnly date, TimeOnly time)
    {
        var stale = await _context.SessionBookings
            .Where(b => b.Status == BookingStatus.Pending
                && (b.SessionDate < date || (b.SessionDate == date && b.TimeSlot < time)))
            .ToListAsync();

        foreach (var booking in stale)
        {
            booking.Status = BookingStatus.Cancelled;
            booking.Notes = string.IsNullOrWhiteSpace(booking.Notes)
                ? "Отменено: тренер не подтвердил запись до начала."
                : $"{booking.Notes} | Отменено: тренер не подтвердил запись до начала.";
        }

        if (stale.Count > 0) await _context.SaveChangesAsync();
        return stale.Count;
    }

    public Task<List<User>> GetClientsOfTrainerAsync(int trainerId) =>
        _context.Users.AsNoTracking()
            .Where(u => u.Role == UserRole.User && u.DeletedAt == null
                && u.SessionBookings.Any(b => b.TrainerId == trainerId && b.Status != BookingStatus.Cancelled))
            .OrderBy(u => u.Name)
            .ToListAsync();

    public Task<bool> IsClientOfTrainerAsync(int trainerId, int userId) =>
        _context.SessionBookings.AnyAsync(b =>
            b.TrainerId == trainerId && b.UserId == userId && b.Status != BookingStatus.Cancelled);

    public Task<int> CountCompletedByTrainerAsync(int trainerId) =>
        _context.SessionBookings.CountAsync(b => b.TrainerId == trainerId && b.Status == BookingStatus.Completed);

    public Task<Dictionary<int, int>> GetCompletedCountsByTrainerAsync() =>
        _context.SessionBookings
            .Where(b => b.Status == BookingStatus.Completed)
            .GroupBy(b => b.TrainerId)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count);

    public async Task AddAsync(SessionBooking booking) => await _context.SessionBookings.AddAsync(booking);

    public Task DeleteAsync(SessionBooking booking)
    {
        _context.SessionBookings.Remove(booking);
        return Task.CompletedTask;
    }

    public Task<int> CountAsync() => _context.SessionBookings.CountAsync();

    public Task<int> CountPendingAsync() =>
        _context.SessionBookings.CountAsync(b => b.Status == BookingStatus.Pending);

    public Task<int> CountActiveByDateAsync(DateOnly date) => Active.CountAsync(b => b.SessionDate == date);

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

    public Task SaveChangesAsync() => _context.SaveChangesAsync();
}
