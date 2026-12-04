using GymManagementApi.Models;
using GymManagementApi.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace GymManagementApi.Repositories.Implementations;

public class TrainerRepository : ITrainerRepository
{
    private readonly AppDbContext _context;

    public TrainerRepository(AppDbContext context) => _context = context;

    public Task<List<Trainer>> GetAllAsync(bool includeArchived = false) =>
        _context.Trainers.AsNoTracking()
            .Where(t => includeArchived || !t.IsArchived)
            .OrderBy(t => t.Id)
            .ToListAsync();

    public Task<Trainer?> GetByIdAsync(int id) =>
        _context.Trainers.AsNoTracking().FirstOrDefaultAsync(t => t.Id == id);

    public Task<Trainer?> GetByIdTrackingAsync(int id) =>
        _context.Trainers.FirstOrDefaultAsync(t => t.Id == id);

    public Task<Trainer?> GetByUserIdAsync(int userId) =>
        _context.Trainers.AsNoTracking().FirstOrDefaultAsync(t => t.UserId == userId);

    public Task<Trainer?> GetByUserIdTrackingAsync(int userId) =>
        _context.Trainers.FirstOrDefaultAsync(t => t.UserId == userId);

    public async Task AddAsync(Trainer trainer) => await _context.Trainers.AddAsync(trainer);

    public async Task<(string TrainerName, int PlansCount)?> GetTopTrainerByWorkoutPlansAsync()
    {
        var top = await _context.WorkoutPlans
            .GroupBy(w => w.TrainerId)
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
