using GymManagementApi.Models;
using GymManagementApi.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace GymManagementApi.Repositories.Implementations;

public class WorkoutPlanRepository : IWorkoutPlanRepository
{
    private readonly AppDbContext _context;

    public WorkoutPlanRepository(AppDbContext context) => _context = context;

    private IQueryable<WorkoutPlan> Detailed =>
        _context.WorkoutPlans
            .AsNoTracking()
            .Include(wp => wp.Trainer)
            .Include(wp => wp.WorkoutExercises)
                .ThenInclude(we => we.Exercise);

    public Task<List<WorkoutPlan>> GetAllAsync(int? trainerId = null, int? assignedUserId = null) =>
        Detailed
            .Where(p => trainerId == null || p.TrainerId == trainerId)
            .Where(p => assignedUserId == null
                || _context.WorkoutPlanAssignments.Any(a => a.WorkoutPlanId == p.Id && a.UserId == assignedUserId))
            .OrderBy(p => p.Id)
            .ToListAsync();

    public Task<WorkoutPlan?> GetByIdAsync(int id) => Detailed.FirstOrDefaultAsync(wp => wp.Id == id);

    public Task<WorkoutPlan?> GetByIdForUpdateAsync(int id) =>
        _context.WorkoutPlans.Include(wp => wp.WorkoutExercises).FirstOrDefaultAsync(wp => wp.Id == id);

    public Task<List<WorkoutPlanAssignment>> GetAssignmentsAsync(int planId) =>
        _context.WorkoutPlanAssignments
            .AsNoTracking()
            .Include(a => a.User)
            .Where(a => a.WorkoutPlanId == planId)
            .OrderBy(a => a.AssignedAt)
            .ToListAsync();

    public Task<WorkoutPlanAssignment?> GetAssignmentAsync(int planId, int userId) =>
        _context.WorkoutPlanAssignments.FirstOrDefaultAsync(a => a.WorkoutPlanId == planId && a.UserId == userId);

    public async Task AddAssignmentAsync(WorkoutPlanAssignment assignment) =>
        await _context.WorkoutPlanAssignments.AddAsync(assignment);

    public void RemoveAssignment(WorkoutPlanAssignment assignment) =>
        _context.WorkoutPlanAssignments.Remove(assignment);

    public async Task AddAsync(WorkoutPlan plan) => await _context.WorkoutPlans.AddAsync(plan);

    public Task DeleteAsync(WorkoutPlan plan)
    {
        _context.WorkoutPlans.Remove(plan);
        return Task.CompletedTask;
    }

    public Task<int> CountAsync() => _context.WorkoutPlans.CountAsync();

    public Task SaveChangesAsync() => _context.SaveChangesAsync();
}
