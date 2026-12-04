using GymManagementApi.Common;
using GymManagementApi.Models;
using GymManagementApi.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace GymManagementApi.Repositories.Implementations;

public class ExerciseRepository : IExerciseRepository
{
    private readonly AppDbContext _context;

    public ExerciseRepository(AppDbContext context) => _context = context;

    public Task<PagedList<Exercise>> GetPageAsync(string? muscleGroup, string? search, PagedQuery page)
    {
        var query = _context.Exercises.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(muscleGroup))
        {
            var mg = muscleGroup.Trim().ToLower();
            query = query.Where(e => e.MuscleGroup.ToLower() == mg);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLower();
            query = query.Where(e => e.Name.ToLower().Contains(s) || e.Description.ToLower().Contains(s));
        }

        return query.OrderBy(e => e.Id).ToPagedListAsync(page);
    }

    public Task<Exercise?> GetByIdAsync(int id) =>
        _context.Exercises.AsNoTracking().FirstOrDefaultAsync(e => e.Id == id);

    public Task<Exercise?> GetByIdTrackingAsync(int id) =>
        _context.Exercises.FirstOrDefaultAsync(e => e.Id == id);

    public Task<Exercise?> GetByIdWithWorkoutExercisesAsync(int id) =>
        _context.Exercises.Include(e => e.WorkoutExercises).FirstOrDefaultAsync(e => e.Id == id);

    public Task<int> CountByIdsAsync(IEnumerable<int> ids)
    {
        var idList = ids.Distinct().ToList();
        return _context.Exercises.CountAsync(e => idList.Contains(e.Id));
    }

    public async Task<bool> IsImageUsedAsync(string imageUrl) =>
        await _context.Exercises.AnyAsync(e => e.ImageUrl == imageUrl)
        || await _context.Trainers.AnyAsync(t => t.ImageUrl == imageUrl);

    public async Task AddAsync(Exercise exercise) => await _context.Exercises.AddAsync(exercise);

    public Task DeleteAsync(Exercise exercise)
    {
        _context.Exercises.Remove(exercise);
        return Task.CompletedTask;
    }

    public Task<int> CountAsync() => _context.Exercises.CountAsync();

    public Task SaveChangesAsync() => _context.SaveChangesAsync();
}
