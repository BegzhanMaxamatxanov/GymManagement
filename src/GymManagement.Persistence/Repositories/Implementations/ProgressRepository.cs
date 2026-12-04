using GymManagementApi.Models;
using GymManagementApi.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace GymManagementApi.Repositories.Implementations;

public class ProgressRepository : IProgressRepository
{
    private readonly AppDbContext _context;

    public ProgressRepository(AppDbContext context) => _context = context;

    public Task<List<DateOnly>> GetWorkoutDatesAsync(int userId, DateOnly from) =>
        _context.WorkoutLogs.AsNoTracking()
            .Where(l => l.UserId == userId && l.Date >= from)
            .OrderBy(l => l.Date)
            .Select(l => l.Date)
            .ToListAsync();

    public Task<bool> HasWorkoutOnAsync(int userId, DateOnly date) =>
        _context.WorkoutLogs.AnyAsync(l => l.UserId == userId && l.Date == date);

    public async Task AddWorkoutAsync(WorkoutLog log) => await _context.WorkoutLogs.AddAsync(log);

    public Task<List<PersonalRecord>> GetRecordsAsync(int userId) =>
        _context.PersonalRecords.AsNoTracking().Where(r => r.UserId == userId).ToListAsync();

    public Task<PersonalRecord?> GetRecordAsync(int userId, string lift) =>
        _context.PersonalRecords.FirstOrDefaultAsync(r => r.UserId == userId && r.Lift == lift);

    public async Task AddRecordAsync(PersonalRecord record) => await _context.PersonalRecords.AddAsync(record);

    public void RemoveRecord(PersonalRecord record) => _context.PersonalRecords.Remove(record);

    public Task SaveChangesAsync() => _context.SaveChangesAsync();
}
