using GymManagementApi.Models;
using GymManagementApi.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace GymManagementApi.Repositories.Implementations;

public class TrainerRepository : ITrainerRepository
{
    private readonly AppDbContext _context;

    public TrainerRepository(AppDbContext context)
    {
        _context = context;
    }

    public async Task<IEnumerable<Trainer>> GetAllAsync()
    {
        return await _context.Trainers.AsNoTracking().ToListAsync();
    }

    public async Task<Trainer?> GetByIdAsync(int id)
    {
        return await _context.Trainers.AsNoTracking().FirstOrDefaultAsync(t => t.Id == id);
    }

    public async Task<Trainer?> GetByIdTrackingAsync(int id)
    {
        return await _context.Trainers.FirstOrDefaultAsync(t => t.Id == id);
    }

    public async Task<Trainer?> GetByIdWithPlansAsync(int id)
    {
        return await _trainerWithRelationsQuery(id);
    }

    private Task<Trainer?> _trainerWithRelationsQuery(int id) =>
        _context.Trainers
            .Include(t => t.WorkoutPlans)
            .Include(t => t.SessionBookings)
            .FirstOrDefaultAsync(t => t.Id == id);

    public async Task<Trainer?> GetByUserIdAsync(int userId)
    {
        return await _context.Trainers
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.UserId == userId);
    }

    public async Task<Trainer?> GetByNameAsync(string name)
    {
        var normalized = name.Trim().ToLower();
        return await _context.Trainers
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.Name.ToLower() == normalized);
    }

    public async Task AddAsync(Trainer trainer)
    {
        await _context.Trainers.AddAsync(trainer);
    }

    public Task UpdateAsync(Trainer trainer)
    {
        _context.Trainers.Update(trainer);
        return Task.CompletedTask;
    }

    public Task DeleteAsync(Trainer trainer)
    {
        _context.Trainers.Remove(trainer);
        return Task.CompletedTask;
    }

    public async Task<bool> HasWorkoutPlansAsync(int trainerId)
    {
        return await _context.WorkoutPlans.AnyAsync(w => w.TrainerId == trainerId);
    }

    public async Task<int> CountAsync()
    {
        return await _context.Trainers.CountAsync();
    }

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

    public async Task SaveChangesAsync()
    {
        await _context.SaveChangesAsync();
    }
}
